using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Modulos;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>Comando crear-empresa-inicial del Worker (S1, D10).</summary>
public sealed class CrearEmpresaInicialManejadorTests
{
    private readonly EmpresasEnMemoria empresas = new();
    private readonly UsuariosEnMemoria usuarios = new();
    private readonly MembresiasEnMemoria membresias = new();
    private readonly SucursalesEnMemoria sucursales = new();
    private readonly ModulosDeEmpresaEnMemoria modulos = new();
    private readonly ContratadosFalsos contratados = new();
    private readonly RelojFalso reloj = new(new DateTimeOffset(2026, 12, 18, 18, 0, 0, TimeSpan.Zero));
    private readonly UnidadDeTrabajoFalsa unidad = new();
    private readonly BitacoraEnMemoria bitacora;

    public CrearEmpresaInicialManejadorTests() => bitacora = new BitacoraEnMemoria(empresas);

    private static CrearEmpresaInicial Comando(string correo = "ana@empresa.mx") =>
        new("abc010101ab1", "ABC SA DE CV", "601", "64000", correo, "Ana", "López", "Paz");

    private CrearEmpresaInicialManejador Manejador(UnidadDeTrabajoFalsa? otra = null) =>
        new(empresas, usuarios, membresias, membresias.Funciones, sucursales, Reglas, modulos, contratados, empresas,
            new ContrasenasFalsas(), new GeneradorFijo(), bitacora, otra ?? unidad, reloj);

    private static ReglasDeModulos Reglas => new(
    [
        new ManifiestoDeModulo("nucleo", "Núcleo", "Base.", EsBase: true, [], []),
        new ManifiestoDeModulo("comercial", "Comercial", "Clientes.", EsBase: false, [], []),
        new ManifiestoDeModulo("facturacion", "Facturación", "CFDI.", EsBase: false, ["comercial"], []),
    ]);

    [Fact]
    public async Task Crea_la_empresa_y_a_su_persona_de_Direccion_con_contrasena_temporal()
    {
        var creada = (await Manejador().ManejarAsync(Comando(" Ana@Empresa.MX "), default)).Valor;

        var empresa = Assert.Single(empresas.Guardadas);
        var usuario = Assert.Single(usuarios.Guardados);
        var membresia = Assert.Single(membresias.Guardadas);
        Assert.Equal(new EmpresaInicialCreada(empresa.Id, usuario.Id, "ana@empresa.mx", "temp-oral-1234-abcd"), creada);
        Assert.Equal("ABC010101AB1", empresa.Rfc.Valor);
        Assert.Equal(empresa.Id, empresas.Activa);
        Assert.Equal("cifrada:temp-oral-1234-abcd", usuario.HashDeContrasena);
        Assert.True(usuario.DebeCambiarContrasena);
        Assert.Equal(usuario.Id, membresia.UsuarioId);
        var funciones = membresias.Funciones.Guardadas;
        Assert.Equal(["Ventas", "Administración", "Dirección"], funciones.Select(f => f.Nombre));
        Assert.Equal([funciones.Single(f => f.EsDireccion).Id], membresia.FuncionIds);
        var matriz = Assert.Single(sucursales.Guardadas);
        Assert.Equal(("MATRIZ", "Matriz", "64000", true), (matriz.Clave, matriz.Nombre, matriz.CodigoPostal, matriz.Activa));
        Assert.Equal(1, unidad.Guardados);
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal(("empresa.creada", "empresa", (Guid?)empresa.Id, (string?)null, (Guid?)empresa.Id),
            (registro.Accion, registro.Entidad, registro.EntidadId, registro.Antes, registro.Empresa));
        Assert.Equal(
            $$$"""{"rfc":"ABC010101AB1","razonSocial":"ABC SA DE CV","regimenFiscal":"601","codigoPostal":"64000","sucursal":{"clave":"MATRIZ","nombre":"Matriz","codigoPostal":"64000","activa":true},"modulos":[],"direccion":{"id":"{{{usuario.Id}}}","nombre":"Ana","apellidoPaterno":"L\u00F3pez","apellidoMaterno":"Paz","correo":"ana@empresa.mx"}}""",
            registro.Despues);
        Assert.DoesNotContain("temp-oral", registro.Despues);
        Assert.Empty(modulos.Guardados);
    }

    [Fact]
    public async Task RF_NUC_13_la_empresa_puede_nacer_con_modulos_activos()
    {
        Assert.True((await Manejador().ManejarAsync(Comando() with { Modulos = "facturacion, Comercial" }, default)).EsExito);

        Assert.Equal(
            [("comercial", true, reloj.Ahora, (Guid?)null), ("facturacion", true, reloj.Ahora, null)],
            modulos.Guardados.Select(m => (m.Clave, m.Activo, m.ActivadoEn, m.ActivadoPor)));
        Assert.Contains(""","modulos":["comercial","facturacion"],""", Assert.Single(bitacora.Registros).Despues);
        Assert.Equal(1, unidad.Guardados);
    }

    [Fact]
    public async Task RF_NUC_13_un_modulo_sin_su_dependencia_detiene_el_alta()
    {
        var error = Assert.IsType<ErrorDeValidacion>((await Manejador().ManejarAsync(
            Comando() with { Rfc = "X", Modulos = "facturacion" }, default)).Error);

        Assert.Equal(["rfc", "modulos"], error.Errores.Keys);
        Assert.Equal(["Para activar Facturación primero activa: Comercial."], error.Errores["modulos"]);
        Assert.Empty(empresas.Guardadas);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task RF_NUC_16_un_modulo_sin_contratar_detiene_el_alta()
    {
        contratados.Excluidos.Add("facturacion");

        var error = (await Manejador().ManejarAsync(Comando() with { Modulos = "comercial,facturacion" }, default)).Error;

        Assert.Equal(new ErrorDeRegla("Tu plan no incluye este módulo. Agrégalo a tu plan para poder activarlo."), error);
        Assert.Empty(empresas.Guardadas);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task Informa_juntos_los_errores_de_la_empresa_y_de_la_persona()
    {
        var error = Assert.IsType<ErrorDeValidacion>((await Manejador().ManejarAsync(
            new CrearEmpresaInicial("X", "ABC", "601", "64000", "no-es-correo", " ", null, null), default)).Error);

        Assert.Equal(["rfc", "correo", "nombre", "apellidoPaterno"], error.Errores.Keys);
        Assert.Empty(empresas.Guardadas);
        Assert.Null(empresas.Activa);
        Assert.Equal(0, unidad.Guardados);
        Assert.Empty(bitacora.Registros);
    }

    [Theory]
    [InlineData("ABC", "ana@empresa.mx", "rfc")]
    [InlineData("ABC010101AB1", " ", "correo")]
    public async Task Un_solo_dato_invalido_tambien_detiene_el_alta(string rfc, string correo, string campo)
    {
        var error = Assert.IsType<ErrorDeValidacion>((await Manejador().ManejarAsync(
            new CrearEmpresaInicial(rfc, "ABC", "601", "64000", correo, "Ana", "López", null), default)).Error);

        Assert.Equal([campo], error.Errores.Keys);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task Un_correo_que_ya_existe_es_conflicto()
    {
        usuarios.Agregar(Crear.Usuario());

        var error = (await Manejador().ManejarAsync(Comando(), default)).Error;

        Assert.Equal(new ErrorDeConflicto("Ya existe una persona con el correo ana@empresa.mx."), error);
        Assert.Empty(empresas.Guardadas);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task Si_la_base_rechaza_un_duplicado_lo_explica()
    {
        var conflicto = new UnidadDeTrabajoFalsa(Resultado.Fallo(new ErrorDeConflicto("El registro ya existe.")));

        var error = (await Manejador(conflicto).ManejarAsync(Comando(), default)).Error;

        Assert.Equal(new ErrorDeConflicto(
            "Ya existe una empresa con el RFC ABC010101AB1 o una persona con el correo ana@empresa.mx."), error);
    }

    [Fact]
    public async Task Otro_error_al_guardar_se_propaga()
    {
        var falla = new UnidadDeTrabajoFalsa(Resultado.Fallo(new ErrorDeRegla("Otra cosa.")));

        var error = (await Manejador(falla).ManejarAsync(Comando(), default)).Error;

        Assert.Equal(new ErrorDeRegla("Otra cosa."), error);
    }
}

/// <summary>Comando restablecer-contrasena del Worker.</summary>
public sealed class RestablecerContrasenaManejadorTests
{
    private readonly UsuariosEnMemoria usuarios = new();
    private readonly MembresiasEnMemoria membresias = new();
    private readonly EmpresasEnMemoria empresas = new();
    private readonly UnidadDeTrabajoFalsa unidad = new();
    private readonly BitacoraEnMemoria bitacora;
    private readonly Guid empresaId = Guid.CreateVersion7();

    public RestablecerContrasenaManejadorTests() => bitacora = new BitacoraEnMemoria(empresas);

    private RestablecerContrasenaManejador Manejador(UnidadDeTrabajoFalsa? otra = null) =>
        new(usuarios, membresias, empresas, new ContrasenasFalsas(), new GeneradorFijo("nueva-temp-0000-zzzz"),
            bitacora, otra ?? unidad);

    private Usuario Persona(string contrasena = "la que olvidó")
    {
        var usuario = Crear.Usuario(contrasena: contrasena);
        usuarios.Agregar(usuario);
        membresias.Agregar(empresaId, usuario.Id, Plantilla.Direccion);
        return usuario;
    }

    [Fact]
    public async Task Asigna_una_contrasena_temporal_y_desbloquea()
    {
        var usuario = Persona();
        var hasta = DateTimeOffset.Parse("2026-12-16T20:00:00Z");
        usuario.BloquearHasta(hasta);

        var restablecida = (await Manejador().ManejarAsync(new RestablecerContrasena("ANA@empresa.mx"), default)).Valor;

        Assert.Equal(new ContrasenaRestablecida("ana@empresa.mx", "nueva-temp-0000-zzzz"), restablecida);
        Assert.Equal("cifrada:nueva-temp-0000-zzzz", usuario.HashDeContrasena);
        Assert.True(usuario.DebeCambiarContrasena);
        Assert.Null(usuario.BloqueadoHasta);
        Assert.Equal(usuario.Id, usuarios.UsuarioActivado);
        Assert.Equal(1, unidad.Guardados);
        Assert.Equal(
            [new RegistroPedido("usuario.contrasena-restablecida", "usuario", usuario.Id,
                """{"temporal":false,"bloqueadaHasta":"2026-12-16T20:00:00+00:00"}""", """{"temporal":true}""",
                empresaId)],
            bitacora.Registros);
    }

    [Fact]
    public async Task Sin_membresia_activa_no_la_restablece_porque_no_hay_bitacora_donde_registrarla()
    {
        var usuario = Persona();
        membresias.Guardadas[0].Desactivar();

        var error = (await Manejador().ManejarAsync(new RestablecerContrasena("ana@empresa.mx"), default)).Error;

        Assert.Equal(new ErrorDeRegla(MensajesDeUsuarios.SinAccesoParaLaConsola("ana@empresa.mx")), error);
        Assert.Equal("cifrada:la que olvidó", usuario.HashDeContrasena);
        Assert.Empty(bitacora.Registros);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task Un_correo_invalido_se_rechaza()
    {
        var error = Assert.IsType<ErrorDeValidacion>(
            (await Manejador().ManejarAsync(new RestablecerContrasena("ana"), default)).Error);

        Assert.Contains("correo", error.Errores.Keys);
    }

    [Fact]
    public async Task Un_correo_que_no_existe_es_no_encontrado()
    {
        var error = (await Manejador().ManejarAsync(new RestablecerContrasena("nadie@empresa.mx"), default)).Error;

        Assert.Equal(new ErrorNoEncontrado("No existe una persona con el correo nadie@empresa.mx."), error);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task Si_no_se_pudo_guardar_lo_informa()
    {
        Persona();
        var falla = new UnidadDeTrabajoFalsa(Resultado.Fallo(new ErrorDeConflicto("Otro cambio.")));

        var error = (await Manejador(falla).ManejarAsync(new RestablecerContrasena("ana@empresa.mx"), default)).Error;

        Assert.Equal(new ErrorDeConflicto("Otro cambio."), error);
    }
}
