using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Infraestructura.Pac.Facturama;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Aplicacion;

/// <summary>RF-FAC-10: con qué PAC timbra la empresa, sin mostrar nunca sus credenciales.</summary>
public sealed class ConfigurarPacTests
{
    private readonly PacFalso uno = new("Uno");
    private readonly PacFalso otro = new("Otro") { FormasDeAcceso = [FormaDeAcceso.UsuarioYContrasena] };
    private readonly CuentasDePacEnMemoria cuentas = new();
    private readonly BitacoraEnMemoria bitacora = new();
    private readonly CredencialesDelPac credenciales;
    private readonly IProveedoresDePac proveedores;
    private UnidadDeTrabajoFalsa unidad = new();

    public ConfigurarPacTests()
    {
        var empresa = new EmpresaActual();
        empresa.Establecer(Guid.CreateVersion7());
        credenciales = new CredencialesDelPac(new CifradorFalso(), empresa);
        proveedores = Proveedores.De("Production", false, uno, otro);
    }

    private static PacCapturado Token(string? secreto = "tok", string proveedor = "Uno") =>
        new() { Proveedor = proveedor, Ambiente = AmbienteDelPac.Pruebas, Acceso = FormaDeAcceso.Token, Secreto = secreto };

    private static PacCapturado Usuario(string? usuario = "ana", string? secreto = " con espacios ", string proveedor = "Otro") =>
        new()
        {
            Proveedor = proveedor,
            Ambiente = AmbienteDelPac.Pruebas,
            Acceso = FormaDeAcceso.UsuarioYContrasena,
            Usuario = usuario,
            Secreto = secreto,
        };

    private Task<Resultado<CuentaDePacDto>> Guardar(PacCapturado datos) =>
        new GuardarPacManejador(cuentas, proveedores, credenciales, bitacora, unidad).ManejarAsync(new GuardarPac(datos), default);

    private Task<Resultado<PruebaDePacDto>> Probar(PacCapturado datos) =>
        new ProbarPacManejador(cuentas, proveedores, credenciales, new Escenario()).ManejarAsync(new ProbarPac(datos), default);

    private async Task<PacDto> Obtener() =>
        (await new ObtenerPacManejador(cuentas, proveedores).ManejarAsync(new ObtenerPac(), default)).Valor;

    private string SecretoDe(CuentaDePac cuenta) => credenciales.Abrir(cuenta)!.Secreto;

    [Fact]
    public async Task Guarda_la_cuenta_con_su_token_cifrado_y_lo_anota_sin_el()
    {
        Assert.Null((await Obtener()).Cuenta);

        var dto = (await Guardar(Token("  tok \n"))).Valor;

        Assert.Equal(new CuentaDePacDto("Uno", AmbienteDelPac.Pruebas, FormaDeAcceso.Token, null, null), dto);
        var cuenta = Assert.Single(cuentas.Guardadas);
        Assert.Equal((true, "tok"), (cuenta.Activa, SecretoDe(cuenta)));
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal(("pac.configurado", "cuenta-de-pac", (Guid?)cuenta.Id), (registro.Accion, registro.Entidad, registro.EntidadId));
        Assert.Null(registro.Antes);
        Assert.Equal(
            new CuentaDePacEnBitacora("Uno", AmbienteDelPac.Pruebas, FormaDeAcceso.Token, null, true), registro.Despues);
        Assert.Equal(1, unidad.Guardados);

        var pac = await Obtener();
        Assert.Equal(dto, pac.Cuenta);
        Assert.Equal([("Uno", "PAC Uno"), ("Otro", "PAC Otro")], pac.Proveedores.Select(p => (p.Clave, p.Nombre)));
        Assert.All(pac.Proveedores, p => Assert.Equal([AmbienteDelPac.Pruebas], p.Ambientes));
        Assert.Equal([FormaDeAcceso.UsuarioYContrasena], pac.Proveedores[1].FormasDeAcceso);
        Assert.All(pac.Proveedores, p => Assert.False(p.Sella));
        var queSella = Proveedores.De("Production", false, new PacFacturama(new FacturamaDeMentira()));
        Assert.True((await new ObtenerPacManejador(cuentas, queSella).ManejarAsync(new ObtenerPac(), default)).Valor.Proveedores[0].Sella);
    }

    [Fact]
    public async Task Otro_PAC_es_otra_cuenta_y_la_anterior_conserva_sus_credenciales()
    {
        await Guardar(Token());

        await Guardar(Usuario(" ana "));

        Assert.Equal([("Uno", false), ("Otro", true)], cuentas.Guardadas.Select(c => (c.Proveedor, c.Activa)));
        Assert.Equal(["tok", " con espacios "], cuentas.Guardadas.Select(SecretoDe));
        Assert.Equal("ana", cuentas.Guardadas[1].Usuario);
        Assert.Equal(
            new CuentaDePacEnBitacora("Uno", AmbienteDelPac.Pruebas, FormaDeAcceso.Token, null, false), bitacora.Registros[1].Antes);
    }

    [Fact]
    public async Task Las_credenciales_nuevas_quitan_la_pausa_tambien_en_las_cuentas_anteriores_del_mismo_PAC()
    {
        await Guardar(Token("viejo"));
        await Guardar(Usuario());
        cuentas.Guardadas[0].Pausar("Sin timbres.", DateTimeOffset.UtcNow);
        cuentas.Guardadas[1].Pausar("Contraseña mala.", DateTimeOffset.UtcNow);

        await Guardar(Token("nuevo"));

        Assert.Equal(["nuevo", " con espacios ", "nuevo"], cuentas.Guardadas.Select(SecretoDe));
        Assert.Equal([null, "Contraseña mala.", null], cuentas.Guardadas.Select(c => c.MotivoDePausa));
        Assert.Equal([false, false, true], cuentas.Guardadas.Select(c => c.Activa));
    }

    [Fact]
    public async Task Cambiar_solo_el_token_usa_la_misma_cuenta()
    {
        await Guardar(Token("viejo"));

        await Guardar(Token("nuevo"));

        Assert.Equal("nuevo", SecretoDe(Assert.Single(cuentas.Guardadas)));
        Assert.Equal(2, bitacora.Registros.Count);
    }

    [Fact]
    public async Task Con_la_contrasena_vacia_y_nada_mas_cambiado_se_conserva_la_guardada()
    {
        await Guardar(Usuario());

        var dto = (await Guardar(Usuario(secreto: ""))).Valor;

        Assert.Equal("ana", dto.Usuario);
        Assert.Equal(" con espacios ", SecretoDe(Assert.Single(cuentas.Guardadas)));
        Assert.Equal((1, 1), (unidad.Guardados, bitacora.Registros.Count));
        // Con otro usuario ya no es la misma.
        Assert.Equal(["Escribe la contraseña de la cuenta en el PAC."], Errores(await Guardar(Usuario("beto", null)))["secreto"]);
        Assert.Equal(["Escribe el token de la cuenta en el PAC."], Errores(await Guardar(Token(" ")))["secreto"]);
    }

    private static IReadOnlyDictionary<string, string[]> Errores<T>(Resultado<T> resultado) =>
        Assert.IsType<ErrorDeValidacion>(resultado.Error).Errores;

    [Fact]
    public async Task Dice_todo_lo_que_falta_en_su_campo()
    {
        var vacio = Errores(await Guardar(new PacCapturado()));
        Assert.Equal(["proveedor", "secreto"], vacio.Keys.Order());
        Assert.Equal(["Elige el PAC."], vacio["proveedor"]);
        Assert.Equal(["proveedor"], Errores(await Guardar(Token(proveedor: "Simulado"))).Keys);

        var incompleto = Errores(await Guardar(new PacCapturado { Proveedor = "Uno", Secreto = "x" }));
        Assert.Equal(["Elige el ambiente."], incompleto["ambiente"]);
        Assert.Equal(["Elige cómo entra la empresa a PAC Uno."], incompleto["acceso"]);

        Assert.Equal(["acceso"], Errores(await Guardar(Token(proveedor: "Otro"))).Keys);
        Assert.Equal(["Escribe el usuario de la cuenta en el PAC."], Errores(await Guardar(Usuario("  ")))["usuario"]);
        Assert.Equal(["usuario"], Errores(await Guardar(Usuario(null))).Keys);
        Assert.Empty(cuentas.Guardadas);
    }

    [Fact]
    public async Task Los_largos_tienen_limite()
    {
        Assert.Equal(
            ["El usuario no puede pasar de 200 caracteres."],
            Errores(await Guardar(Usuario(new string('a', 201))))["usuario"]);
        Assert.Equal(["No puede pasar de 4000 caracteres."], Errores(await Guardar(Token(new string('a', 4001))))["secreto"]);
        Assert.True((await Guardar(Usuario(new string('a', 200), new string('a', 4000)))).EsExito);
    }

    [Fact]
    public async Task Produccion_no_se_puede_elegir_si_el_servidor_no_la_habilita()
    {
        var error = Errores(await Guardar(new PacCapturado
        {
            Proveedor = "Uno", Ambiente = AmbienteDelPac.Produccion, Acceso = FormaDeAcceso.Token, Secreto = "x",
        }));

        Assert.Equal(["Ese ambiente de PAC Uno no está habilitado en este servidor."], error["ambiente"]);
    }

    [Fact]
    public async Task Si_otra_persona_guardo_al_mismo_tiempo_se_explica()
    {
        unidad = new UnidadDeTrabajoFalsa(new ErrorDeConflicto("El registro ya existe."));
        Assert.Equal(
            "Otra persona configuró el PAC al mismo tiempo. Vuelve a cargar la página.",
            Assert.IsType<ErrorDeConflicto>((await Guardar(Token())).Error).Mensaje);

        var otra = new ErrorDeRegla("Otra falla.");
        cuentas.Guardadas.Clear();
        unidad = new UnidadDeTrabajoFalsa(otra);
        Assert.Same(otra, (await Guardar(Token())).Error);
    }

    [Fact]
    public async Task Probar_usa_lo_capturado_y_no_guarda_nada()
    {
        Assert.Null((await Probar(Usuario())).Valor.Problema);

        var acceso = Assert.Single(otro.Accesos);
        Assert.Equal(
            (AmbienteDelPac.Pruebas, FormaDeAcceso.UsuarioYContrasena, "ana", " con espacios "),
            (acceso.Ambiente, acceso.Forma, acceso.Usuario, acceso.Secreto));
        Assert.Equal(Crear.Emisor, otro.Emisor);
        Assert.Empty(cuentas.Guardadas);
        otro.ProblemaAlProbar = "Contraseña incorrecta.";
        Assert.Equal("Contraseña incorrecta.", (await Probar(Usuario())).Valor.Problema);
        Assert.Equal(["secreto"], Errores(await Probar(Usuario(secreto: null))).Keys);
    }

    [Fact]
    public async Task Probar_sin_escribir_la_contrasena_prueba_la_guardada()
    {
        await Guardar(Token());
        Assert.Null((await Probar(Token(null))).Valor.Problema);
        Assert.Equal("tok", Assert.Single(uno.Accesos).Secreto);

        // Se perdió la llave maestra, o alguien copió el secreto de otra cuenta.
        cuentas.Guardadas[0].CambiarAcceso(FormaDeAcceso.Token, null, new SecretoCifrado(1, [1, 2]));
        Assert.Equal(
            "No se pudieron leer las credenciales guardadas del PAC. Captúralas otra vez.",
            (await Probar(Token(null))).Valor.Problema);
    }

    [Fact]
    public async Task La_pausa_se_muestra_con_su_motivo_y_uno_largo_se_corta()
    {
        await Guardar(Token());
        var desde = new DateTimeOffset(2027, 1, 5, 0, 0, 0, TimeSpan.Zero);

        cuentas.Guardadas[0].Pausar("Sin timbres.", desde);
        Assert.Equal(new PausaDelPacDto("Sin timbres.", desde), (await Obtener()).Cuenta!.Pausa);
        cuentas.Guardadas[0].Pausar(new string('a', 501), desde);
        Assert.Equal(500, (await Obtener()).Cuenta!.Pausa!.Motivo.Length);
    }

    [Fact]
    public async Task Solo_una_cuenta_que_ya_no_se_usa_olvida_sus_credenciales()
    {
        await Guardar(Token());
        var cuenta = cuentas.Guardadas[0];
        Assert.Throws<InvalidOperationException>(cuenta.OlvidarCredenciales);

        cuenta.Pausar("Sin timbres.", DateTimeOffset.UtcNow);
        cuenta.Desactivar();
        cuenta.OlvidarCredenciales();

        Assert.Equal((null, null), (cuenta.Secreto, cuenta.MotivoDePausa));
        Assert.Null(credenciales.Abrir(cuenta));
    }
}
