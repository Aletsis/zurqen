using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>RF-NUC-01 y RNF-SEG-04: iniciar sesión.</summary>
public sealed class IniciarSesionManejadorTests
{
    private readonly AutenticadorFalso autenticador = new();
    private readonly MembresiasEnMemoria membresias = new();

    private IniciarSesionManejador Manejador() => new(autenticador, membresias);

    [Fact]
    public async Task Con_credenciales_correctas_abre_la_sesion_en_su_primera_empresa_activa()
    {
        var usuario = Crear.Usuario();
        membresias.Agregar(Guid.CreateVersion7(), usuario.Id).Desactivar();
        membresias.Agregar(Guid.CreateVersion7(), usuario.Id);
        membresias.Agregar(Guid.CreateVersion7(), usuario.Id);
        var primera = (await membresias.ListarActivasAsync(usuario.Id, default))[0].EmpresaId;
        autenticador.Respuesta = new VerificacionDeCredenciales.Correctas(usuario);

        var sesion = (await Manejador().ManejarAsync(new IniciarSesion("ana@empresa.mx", "secreto"), default)).Valor;

        Assert.Equal(new SesionIniciada(usuario.Id, primera, false), sesion);
        Assert.Equal(("ana@empresa.mx", "secreto"), autenticador.Verificado);
        Assert.Equal([(usuario, primera)], autenticador.Abiertas);
    }

    [Fact]
    public async Task Con_segundo_factor_activo_solo_abre_un_inicio_pendiente()
    {
        var usuario = Crear.ConSegundoFactor();
        var empresa = Guid.CreateVersion7();
        membresias.Agregar(empresa, usuario.Id);
        autenticador.Respuesta = new VerificacionDeCredenciales.Correctas(usuario);

        var sesion = (await Manejador().ManejarAsync(new IniciarSesion("ana@empresa.mx", "x"), default)).Valor;

        Assert.Equal(new SesionIniciada(usuario.Id, empresa, RequiereSegundoFactor: true), sesion);
        Assert.Equal([(usuario, empresa)], autenticador.Pendientes);
        Assert.Empty(autenticador.Abiertas);
    }

    [Fact]
    public async Task Credenciales_incorrectas_dan_un_mensaje_que_no_revela_si_el_correo_existe()
    {
        autenticador.Respuesta = new VerificacionDeCredenciales.Incorrectas();

        var error = (await Manejador().ManejarAsync(new IniciarSesion("ana@empresa.mx", "mala"), default)).Error;

        Assert.Equal(new ErrorDeAutenticacion("El correo o la contraseña no son correctos."), error);
        Assert.Empty(autenticador.Abiertas);
    }

    [Fact]
    public async Task Una_cuenta_bloqueada_informa_hasta_cuando()
    {
        var hasta = DateTimeOffset.UtcNow.AddMinutes(15);
        autenticador.Respuesta = new VerificacionDeCredenciales.Bloqueadas(hasta);

        var error = (await Manejador().ManejarAsync(new IniciarSesion("ana@empresa.mx", "x"), default)).Error;

        Assert.Equal(new ErrorDeBloqueo(
            "Tu cuenta está bloqueada por demasiados intentos fallidos. Espera unos minutos y vuelve a intentarlo.",
            hasta), error);
        Assert.Empty(autenticador.Abiertas);
    }

    [Fact]
    public async Task Una_persona_desactivada_no_entra()
    {
        var usuario = Crear.Usuario();
        usuario.Desactivar();
        membresias.Agregar(Guid.CreateVersion7(), usuario.Id);
        autenticador.Respuesta = new VerificacionDeCredenciales.Correctas(usuario);

        var error = (await Manejador().ManejarAsync(new IniciarSesion("ana@empresa.mx", "x"), default)).Error;

        Assert.Equal(new ErrorDeAcceso(
            "Tu cuenta está desactivada. Pide ayuda a quien administra los usuarios de tu empresa."), error);
        Assert.Empty(autenticador.Abiertas);
    }

    [Fact]
    public async Task Sin_membresia_activa_no_entra()
    {
        var usuario = Crear.Usuario();
        membresias.Agregar(Guid.CreateVersion7(), usuario.Id).Desactivar();
        autenticador.Respuesta = new VerificacionDeCredenciales.Correctas(usuario);

        var error = (await Manejador().ManejarAsync(new IniciarSesion("ana@empresa.mx", "x"), default)).Error;

        Assert.Equal(new ErrorDeAcceso(
            "No tienes acceso activo a ninguna empresa. Pide ayuda a quien administra los usuarios de tu empresa."),
            error);
        Assert.Empty(autenticador.Abiertas);
    }

    [Theory]
    [InlineData(null, null, true, true)]
    [InlineData("  ", "x", true, false)]
    [InlineData("ana@empresa.mx", "", false, true)]
    public async Task Correo_y_contrasena_son_obligatorios(
        string? correo, string? contrasena, bool faltaCorreo, bool faltaContrasena)
    {
        var error = Assert.IsType<ErrorDeValidacion>(
            (await Manejador().ManejarAsync(new IniciarSesion(correo, contrasena), default)).Error);

        Assert.Equal(faltaCorreo, error.Errores.TryGetValue("correo", out var deCorreo));
        Assert.Equal(faltaContrasena, error.Errores.TryGetValue("contrasena", out var deContrasena));
        if (faltaCorreo)
        {
            Assert.Equal(["Escribe tu correo."], deCorreo!);
        }

        if (faltaContrasena)
        {
            Assert.Equal(["Escribe tu contraseña."], deContrasena!);
        }

        Assert.Null(autenticador.Verificado);
    }
}

public sealed class ObtenerSesionManejadorTests
{
    private readonly UsuariosEnMemoria usuarios = new();
    private readonly MembresiasEnMemoria membresias = new();
    private readonly EmpresasEnMemoria empresas = new();
    private readonly AutenticadorFalso autenticador = new();

    private ObtenerSesionManejador Manejador(Guid? empresaId, Guid? usuarioId)
    {
        var contexto = new ContextoFijo(empresaId, usuarioId);
        return new ObtenerSesionManejador(contexto, contexto, usuarios, membresias, empresas, autenticador);
    }

    private (Usuario Usuario, Guid EmpresaId, Membresia Membresia) PersonaConEmpresa()
    {
        var usuario = Crear.Usuario();
        usuarios.Agregar(usuario);
        var empresa = Crear.Empresa();
        empresas.Agregar(empresa);
        var membresia = membresias.Agregar(empresa.Id, usuario.Id, Funcion.Administracion, Funcion.Direccion);
        return (usuario, empresa.Id, membresia);
    }

    [Fact]
    public async Task Regresa_la_persona_la_empresa_y_sus_funciones()
    {
        var (usuario, empresaId, _) = PersonaConEmpresa();
        usuario.AsignarContrasenaTemporal("temporal");

        var sesion = (await Manejador(empresaId, usuario.Id).ManejarAsync(new ObtenerSesion(), default)).Valor;

        Assert.Equal(new UsuarioDeSesionDto(usuario.Id, "ana@empresa.mx", "Ana López"), sesion.Usuario);
        Assert.Equal(new EmpresaDeSesionDto(empresaId, "ABC010101AB1", "ABC SA DE CV"), sesion.Empresa);
        Assert.Equal([Funcion.Administracion, Funcion.Direccion], sesion.Funciones);
        Assert.True(sesion.DebeCambiarContrasena);
        Assert.Equal(new SegundoFactorDeSesionDto(false, true, true, 0), sesion.SegundoFactor);
        Assert.Equal(0, autenticador.Cerradas);
    }

    [Fact]
    public async Task Con_el_segundo_factor_activo_dice_cuantos_codigos_de_recuperacion_quedan()
    {
        var usuario = Crear.ConSegundoFactor();
        usuario.UsarCodigoDeRecuperacion(new CodigosFalsos().Cifrar("dos"));
        usuarios.Agregar(usuario);
        var empresa = Crear.Empresa();
        empresas.Agregar(empresa);
        membresias.Agregar(empresa.Id, usuario.Id, Funcion.Direccion);

        var sesion = (await Manejador(empresa.Id, usuario.Id).ManejarAsync(new ObtenerSesion(), default)).Valor;

        Assert.Equal(new SegundoFactorDeSesionDto(true, true, false, 2), sesion.SegundoFactor);
    }

    [Fact]
    public async Task A_Ventas_no_se_le_exige_el_segundo_factor()
    {
        var usuario = Crear.Usuario();
        usuarios.Agregar(usuario);
        var empresa = Crear.Empresa();
        empresas.Agregar(empresa);
        membresias.Agregar(empresa.Id, usuario.Id, Funcion.Ventas);

        var sesion = (await Manejador(empresa.Id, usuario.Id).ManejarAsync(new ObtenerSesion(), default)).Valor;

        Assert.Equal(new SegundoFactorDeSesionDto(false, false, false, 0), sesion.SegundoFactor);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task Sin_persona_o_sin_empresa_la_sesion_no_es_valida(bool conEmpresa, bool conUsuario)
    {
        var (usuario, empresaId, _) = PersonaConEmpresa();

        var error = (await Manejador(conEmpresa ? empresaId : null, conUsuario ? usuario.Id : null)
            .ManejarAsync(new ObtenerSesion(), default)).Error;

        Assert.Equal(new ErrorDeAutenticacion("Tu sesión ya no es válida. Inicia sesión de nuevo."), error);
    }

    public static TheoryData<string> Cambios => ["persona desactivada", "membresía desactivada", "sin persona",
        "sin membresía", "sin empresa"];

    [Theory]
    [MemberData(nameof(Cambios))]
    public async Task Si_cambio_algo_despues_de_entrar_cierra_la_sesion(string cambio)
    {
        var (usuario, empresaId, membresia) = PersonaConEmpresa();
        switch (cambio)
        {
            case "persona desactivada": usuario.Desactivar(); break;
            case "membresía desactivada": membresia.Desactivar(); break;
            case "sin persona": usuarios.Guardados.Clear(); break;
            case "sin membresía": membresias.Guardadas.Clear(); break;
            default: empresas.Guardadas.Clear(); break;
        }

        var error = (await Manejador(empresaId, usuario.Id).ManejarAsync(new ObtenerSesion(), default)).Error;

        Assert.Equal(new ErrorDeAutenticacion("Tu sesión ya no es válida. Inicia sesión de nuevo."), error);
        Assert.Equal(1, autenticador.Cerradas);
    }
}

public sealed class CambiarContrasenaManejadorTests
{
    private const string Actual = "contraseña actual";
    private const string Nueva = "contraseña nueva larga";

    private readonly UsuariosEnMemoria usuarios = new();
    private readonly AutenticadorFalso autenticador = new();
    private readonly UnidadDeTrabajoFalsa unidad = new();
    private readonly Usuario usuario = Crear.Usuario(contrasena: Actual);
    private readonly Guid empresaId = Guid.CreateVersion7();

    public CambiarContrasenaManejadorTests() => usuarios.Agregar(usuario);

    private CambiarContrasenaManejador Manejador(
        Guid? usuarioId = null, bool sinUsuario = false, bool sinEmpresa = false, UnidadDeTrabajoFalsa? otra = null)
    {
        var contexto = new ContextoFijo(sinEmpresa ? null : empresaId, sinUsuario ? null : usuarioId ?? usuario.Id);
        return new(contexto, contexto, usuarios, new ContrasenasFalsas(), otra ?? unidad, autenticador);
    }

    [Fact]
    public async Task Cambia_la_contrasena_la_vuelve_definitiva_y_renueva_la_sesion()
    {
        usuario.AsignarContrasenaTemporal(new ContrasenasFalsas().Cifrar(usuario, Actual));
        var sello = usuario.SelloDeSeguridad;

        var resultado = await Manejador().ManejarAsync(new CambiarContrasena(Actual, Nueva), default);

        Assert.Same(SinContenido.Valor, resultado.Valor);
        Assert.Equal($"cifrada:{Nueva}", usuario.HashDeContrasena);
        Assert.False(usuario.DebeCambiarContrasena);
        Assert.NotEqual(sello, usuario.SelloDeSeguridad);
        Assert.Equal(1, unidad.Guardados);
        Assert.Equal([(usuario, empresaId)], autenticador.Abiertas);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("otra contraseña")]
    public async Task La_contrasena_actual_debe_ser_correcta(string? actual)
    {
        var error = Assert.IsType<ErrorDeValidacion>(
            (await Manejador().ManejarAsync(new CambiarContrasena(actual, Nueva), default)).Error);

        Assert.Equal(["La contraseña actual no es correcta."], error.Errores["contrasenaActual"]);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task La_contrasena_nueva_debe_cumplir_las_reglas()
    {
        var error = Assert.IsType<ErrorDeValidacion>(
            (await Manejador().ManejarAsync(new CambiarContrasena(Actual, "corta"), default)).Error);

        Assert.Equal(["La contraseña debe tener al menos 12 caracteres."], error.Errores["contrasenaNueva"]);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task La_contrasena_nueva_debe_ser_distinta()
    {
        var error = Assert.IsType<ErrorDeValidacion>(
            (await Manejador().ManejarAsync(new CambiarContrasena(Actual, Actual), default)).Error);

        Assert.Equal(["La contraseña nueva debe ser distinta de la actual."], error.Errores["contrasenaNueva"]);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task Si_no_se_pudo_guardar_no_renueva_la_sesion()
    {
        var falla = new UnidadDeTrabajoFalsa(Resultado.Fallo(new ErrorDeConflicto("Otro cambio.")));

        var error = (await Manejador(otra: falla).ManejarAsync(new CambiarContrasena(Actual, Nueva), default)).Error;

        Assert.Equal(new ErrorDeConflicto("Otro cambio."), error);
        Assert.Empty(autenticador.Abiertas);
    }

    [Fact]
    public async Task Sin_sesion_valida_responde_401()
    {
        var otraPersona = Crear.Usuario("otra@empresa.mx", Actual);
        otraPersona.Desactivar();
        usuarios.Agregar(otraPersona);
        var comando = new CambiarContrasena(Actual, Nueva);
        var esperado = new ErrorDeAutenticacion("Tu sesión ya no es válida. Inicia sesión de nuevo.");

        Assert.Equal(esperado, (await Manejador(sinUsuario: true).ManejarAsync(comando, default)).Error);
        Assert.Equal(esperado, (await Manejador(sinEmpresa: true).ManejarAsync(comando, default)).Error);
        Assert.Equal(esperado, (await Manejador(Guid.CreateVersion7()).ManejarAsync(comando, default)).Error);
        Assert.Equal(esperado, (await Manejador(otraPersona.Id).ManejarAsync(comando, default)).Error);
        Assert.Equal(0, unidad.Guardados);
    }
}

public sealed class CerrarSesionManejadorTests
{
    [Fact]
    public async Task Cierra_la_sesion_del_navegador()
    {
        var autenticador = new AutenticadorFalso();

        var resultado = await new CerrarSesionManejador(autenticador).ManejarAsync(new CerrarSesion(), default);

        Assert.Same(SinContenido.Valor, resultado.Valor);
        Assert.Equal(1, autenticador.Cerradas);
    }
}
