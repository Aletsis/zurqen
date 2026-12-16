using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.SegundoFactor;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>RF-NUC-02: activar el segundo factor con el QR y confirmarlo con el primer código.</summary>
public sealed class ActivacionDelSegundoFactorTests
{
    private readonly UsuariosEnMemoria usuarios = new();
    private readonly TotpFalso totp = new();
    private readonly UnidadDeTrabajoFalsa unidadDeTrabajo = new();
    private readonly AutenticadorFalso autenticador = new();
    private readonly BitacoraEnMemoria bitacora = new();
    private readonly Guid empresaId = Guid.CreateVersion7();

    private Usuario Persona(Usuario? usuario = null)
    {
        usuario ??= Crear.Usuario("ana+mx@empresa.mx");
        usuarios.Agregar(usuario);
        return usuario;
    }

    private IniciarActivacionManejador Iniciar(Guid? usuarioId) =>
        new(new ContextoFijo(empresaId, usuarioId), usuarios, totp, bitacora, unidadDeTrabajo);

    private ConfirmarActivacionManejador Confirmar(Guid? usuarioId, Guid? empresa = null) =>
        new(new ContextoFijo(empresa ?? empresaId, usuarioId), new ContextoFijo(empresa ?? empresaId, usuarioId),
            usuarios, totp, new CodigosFalsos(), unidadDeTrabajo, autenticador, bitacora);

    [Fact]
    public async Task Iniciar_guarda_una_clave_nueva_y_entrega_la_uri_y_la_clave_para_la_app()
    {
        var usuario = Persona();

        var activacion = (await Iniciar(usuario.Id).ManejarAsync(new IniciarActivacion(), default)).Valor;

        Assert.Equal(
            "otpauth://totp/ZURQEN:ana%2Bmx%40empresa.mx?secret=CLAVE1&issuer=ZURQEN&algorithm=SHA1&digits=6&period=30",
            activacion.Uri);
        Assert.Equal("CLAVE1", activacion.Clave);
        Assert.Equal("cifrada-1", usuario.ClaveDelAutenticador);
        Assert.False(usuario.SegundoFactorActivo);
        Assert.Equal(1, unidadDeTrabajo.Guardados);
        Assert.Equal(
            [new RegistroPedido("segundo-factor.activacion-iniciada", "usuario", usuario.Id, null, null, null)],
            bitacora.Registros);
    }

    [Fact]
    public async Task Iniciar_otra_vez_reemplaza_la_clave()
    {
        var usuario = Persona();
        await Iniciar(usuario.Id).ManejarAsync(new IniciarActivacion(), default);

        var segunda = (await Iniciar(usuario.Id).ManejarAsync(new IniciarActivacion(), default)).Valor;

        Assert.Equal("CLAVE2", segunda.Clave);
        Assert.Equal("cifrada-2", usuario.ClaveDelAutenticador);
    }

    [Fact]
    public async Task Iniciar_con_el_segundo_factor_activo_es_un_conflicto()
    {
        var usuario = Persona(Crear.ConSegundoFactor());

        var error = (await Iniciar(usuario.Id).ManejarAsync(new IniciarActivacion(), default)).Error;

        Assert.Equal(new ErrorDeConflicto("Ya tienes activado el segundo factor."), error);
        Assert.Equal(0, unidadDeTrabajo.Guardados);
    }

    [Fact]
    public async Task Iniciar_sin_sesion_o_desactivada_no_es_valido()
    {
        var desactivada = Persona();
        desactivada.Desactivar();

        var sinSesion = (await Iniciar(null).ManejarAsync(new IniciarActivacion(), default)).Error;
        var deDesactivada = (await Iniciar(desactivada.Id).ManejarAsync(new IniciarActivacion(), default)).Error;
        var deNadie = (await Iniciar(Guid.CreateVersion7()).ManejarAsync(new IniciarActivacion(), default)).Error;

        var esperado = new ErrorDeAutenticacion(MensajesDeSesion.SesionNoValida);
        Assert.All(new[] { sinSesion, deDesactivada, deNadie }, e => Assert.Equal(esperado, e));
        Assert.Equal(0, totp.ClavesGeneradas);
    }

    [Fact]
    public async Task Iniciar_informa_si_no_pudo_guardar()
    {
        var usuario = Persona();
        var falla = new ErrorDeConflicto("falló");

        var error = (await new IniciarActivacionManejador(
                new ContextoFijo(empresaId, usuario.Id), usuarios, totp, bitacora, new UnidadDeTrabajoFalsa(falla))
            .ManejarAsync(new IniciarActivacion(), default)).Error;

        Assert.Equal(falla, error);
    }

    [Fact]
    public async Task Confirmar_con_el_codigo_correcto_lo_activa_entrega_los_codigos_y_renueva_la_cookie()
    {
        var usuario = Persona();
        await Iniciar(usuario.Id).ManejarAsync(new IniciarActivacion(), default);
        var sello = usuario.SelloDeSeguridad;

        var confirmada = (await Confirmar(usuario.Id).ManejarAsync(new ConfirmarActivacion(" 123 456 "), default)).Valor;

        Assert.Equal(CodigosFalsos.Generados, confirmada.CodigosDeRecuperacion);
        Assert.True(usuario.SegundoFactorActivo);
        Assert.Equal(1000, usuario.UltimoPasoDelAutenticador);
        Assert.Equal(["cifrado:uno", "cifrado:dos", "cifrado:tres"], usuario.CodigosDeRecuperacion);
        Assert.Equal(("cifrada-1", "123456"), totp.Verificado);
        Assert.NotEqual(sello, usuario.SelloDeSeguridad);
        Assert.Equal(2, unidadDeTrabajo.Guardados);
        Assert.Equal([(usuario, empresaId)], autenticador.Abiertas);
    }

    [Fact]
    public async Task RF_NUC_05_la_activacion_queda_en_la_bitacora_sin_la_clave_ni_los_codigos()
    {
        var usuario = Persona();
        await Iniciar(usuario.Id).ManejarAsync(new IniciarActivacion(), default);

        await Confirmar(usuario.Id).ManejarAsync(new ConfirmarActivacion("123456"), default);

        Assert.Equal(
            [new RegistroPedido("segundo-factor.activacion-iniciada", "usuario", usuario.Id, null, null, null),
                new RegistroPedido(
                "segundo-factor.activado",
                "usuario",
                usuario.Id,
                """{"activo":false,"codigosDeRecuperacionRestantes":0}""",
                """{"activo":true,"codigosDeRecuperacionRestantes":3}""",
                null)],
            bitacora.Registros);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("abcdef")]
    public async Task Confirmar_sin_6_digitos_responde_por_campo(string? codigo)
    {
        var usuario = Persona();
        await Iniciar(usuario.Id).ManejarAsync(new IniciarActivacion(), default);

        var error = Assert.IsType<ErrorDeValidacion>(
            (await Confirmar(usuario.Id).ManejarAsync(new ConfirmarActivacion(codigo), default)).Error);

        Assert.Equal(["Escribe los 6 dígitos que muestra tu app de autenticación."], error.Errores["codigo"]);
        Assert.Null(totp.Verificado);
    }

    [Fact]
    public async Task Confirmar_con_un_codigo_incorrecto_no_lo_activa()
    {
        var usuario = Persona();
        await Iniciar(usuario.Id).ManejarAsync(new IniciarActivacion(), default);

        var error = Assert.IsType<ErrorDeValidacion>(
            (await Confirmar(usuario.Id).ManejarAsync(new ConfirmarActivacion("654321"), default)).Error);

        Assert.Equal([MensajesDeSegundoFactor.CodigoIncorrecto], error.Errores["codigo"]);
        Assert.False(usuario.SegundoFactorActivo);
        Assert.Empty(autenticador.Abiertas);
        Assert.Equal(["segundo-factor.activacion-iniciada"], bitacora.Registros.Select(r => r.Accion));
    }

    [Fact]
    public async Task Confirmar_sin_haber_iniciado_es_una_regla()
    {
        var usuario = Persona();

        var error = (await Confirmar(usuario.Id).ManejarAsync(new ConfirmarActivacion("123456"), default)).Error;

        Assert.Equal(new ErrorDeRegla(MensajesDeSegundoFactor.SinActivacion), error);
    }

    [Fact]
    public async Task Confirmar_con_el_segundo_factor_activo_es_un_conflicto()
    {
        var usuario = Persona(Crear.ConSegundoFactor());

        var error = (await Confirmar(usuario.Id).ManejarAsync(new ConfirmarActivacion("123456"), default)).Error;

        Assert.Equal(new ErrorDeConflicto(MensajesDeSegundoFactor.YaActivo), error);
        Assert.Equal(1000, usuario.UltimoPasoDelAutenticador);
    }

    [Fact]
    public async Task Confirmar_sin_sesion_completa_no_es_valido()
    {
        var usuario = Persona();
        var desactivada = Persona(Crear.Usuario("otra@empresa.mx"));
        desactivada.Desactivar();
        var esperado = new ErrorDeAutenticacion(MensajesDeSesion.SesionNoValida);

        var sinUsuario = (await Confirmar(null).ManejarAsync(new ConfirmarActivacion("123456"), default)).Error;
        var sinEmpresa = (await new ConfirmarActivacionManejador(
                new ContextoFijo(null, usuario.Id), new ContextoFijo(null, usuario.Id), usuarios, totp,
                new CodigosFalsos(), unidadDeTrabajo, autenticador, bitacora)
            .ManejarAsync(new ConfirmarActivacion("123456"), default)).Error;
        var deDesactivada = (await Confirmar(desactivada.Id).ManejarAsync(new ConfirmarActivacion("123456"), default)).Error;

        Assert.All(new[] { sinUsuario, sinEmpresa, deDesactivada }, e => Assert.Equal(esperado, e));
    }

    [Fact]
    public async Task Confirmar_informa_si_no_pudo_guardar_y_no_renueva_la_cookie()
    {
        var usuario = Persona();
        usuario.PrepararSegundoFactor("cifrada-1");
        var falla = new ErrorDeConflicto("falló");

        var error = (await new ConfirmarActivacionManejador(
                new ContextoFijo(empresaId, usuario.Id), new ContextoFijo(empresaId, usuario.Id), usuarios, totp,
                new CodigosFalsos(), new UnidadDeTrabajoFalsa(falla), autenticador, bitacora)
            .ManejarAsync(new ConfirmarActivacion("123456"), default)).Error;

        Assert.Equal(falla, error);
        Assert.Empty(autenticador.Abiertas);
    }
}

/// <summary>RF-NUC-02 y RNF-SEG-04: al entrar, el código de la app o uno de recuperación después de la contraseña.</summary>
public sealed class VerificacionDelSegundoFactorTests
{
    private readonly AutenticadorFalso autenticador = new();
    private readonly MembresiasEnMemoria membresias = new();
    private readonly UnidadDeTrabajoFalsa unidadDeTrabajo = new();
    private readonly TotpFalso totp = new() { Paso = 1001 };
    private readonly Guid empresaId = Guid.CreateVersion7();
    private DoblesDeBitacora bitacora = null!;

    private CompletarInicioDeSesion Completar(UnidadDeTrabajoFalsa? unidad = null)
    {
        unidad ??= unidadDeTrabajo;
        bitacora = new DoblesDeBitacora(membresias, unidad);
        return new CompletarInicioDeSesion(autenticador, membresias, unidad, bitacora.Crear());
    }

    private VerificarSegundoFactorManejador Verificar() => new(Completar(), totp);

    private UsarCodigoDeRecuperacionManejador Recuperar() => new(Completar(), new CodigosFalsos());

    private Usuario Pendiente(Usuario? usuario = null)
    {
        usuario ??= Crear.ConSegundoFactor();
        membresias.Agregar(empresaId, usuario.Id, Plantilla.Direccion);
        autenticador.Pendiente = new InicioPendiente(usuario, empresaId);
        return usuario;
    }

    [Fact]
    public async Task Con_el_codigo_correcto_abre_la_sesion_y_reinicia_los_intentos()
    {
        var usuario = Pendiente();
        usuario.RegistrarIntentoFallido();

        var resultado = await Verificar().ManejarAsync(new VerificarSegundoFactor("123 456"), default);

        Assert.True(resultado.EsExito);
        Assert.Equal(1001, usuario.UltimoPasoDelAutenticador);
        Assert.Equal(0, usuario.IntentosFallidos);
        Assert.Equal(1, unidadDeTrabajo.Guardados);
        Assert.Equal([(usuario, empresaId)], autenticador.Abiertas);
        Assert.Equal(0, autenticador.IntentosFallidos);
        Assert.Equal(
            [new RegistroPedido("sesion.iniciada", "usuario", usuario.Id, null, """{"metodo":"Autenticador"}""", empresaId)],
            bitacora.Bitacora.Registros);
    }

    [Fact]
    public async Task Un_codigo_repetido_no_sirve_y_cuenta_como_intento_fallido()
    {
        var usuario = Pendiente();
        totp.Paso = 1000;

        var error = Assert.IsType<ErrorDeValidacion>(
            (await Verificar().ManejarAsync(new VerificarSegundoFactor("123456"), default)).Error);

        Assert.Equal([MensajesDeSegundoFactor.CodigoIncorrecto], error.Errores["codigo"]);
        Assert.Equal(1, autenticador.IntentosFallidos);
        Assert.Equal(1000, usuario.UltimoPasoDelAutenticador);
        Assert.Empty(autenticador.Abiertas);
    }

    [Fact]
    public async Task Un_codigo_incorrecto_cuenta_como_intento_fallido()
    {
        Pendiente();

        var error = Assert.IsType<ErrorDeValidacion>(
            (await Verificar().ManejarAsync(new VerificarSegundoFactor("000000"), default)).Error);

        Assert.Equal([MensajesDeSegundoFactor.CodigoIncorrecto], error.Errores["codigo"]);
        Assert.Equal(1, autenticador.IntentosFallidos);
        Assert.Equal(0, unidadDeTrabajo.Guardados);
        Assert.Empty(bitacora.Bitacora.Registros);
    }

    [Fact]
    public async Task El_intento_que_llega_al_limite_bloquea_la_cuenta()
    {
        Pendiente();
        autenticador.IntentosParaBloquear = 1;

        var error = (await Verificar().ManejarAsync(new VerificarSegundoFactor("000000"), default)).Error;

        Assert.Equal(new ErrorDeBloqueo(MensajesDeSesion.CuentaBloqueada, autenticador.BloqueoNuevo), error);
    }

    [Fact]
    public async Task RF_NUC_05_el_codigo_que_bloquea_la_cuenta_queda_en_la_bitacora_de_la_empresa_pendiente()
    {
        var usuario = Pendiente();
        autenticador.IntentosParaBloquear = 1;
        autenticador.BloqueoNuevo = new DateTimeOffset(2027, 1, 12, 18, 15, 0, TimeSpan.Zero);

        await Verificar().ManejarAsync(new VerificarSegundoFactor("000000"), default);

        Assert.Equal(
            [new RegistroPedido("sesion.cuenta-bloqueada", "usuario", usuario.Id, null,
                """{"motivo":"CodigoDelSegundoFactor","bloqueadaHasta":"2027-01-12T18:15:00+00:00"}""", empresaId)],
            bitacora.Bitacora.Registros);
        Assert.Equal(1, unidadDeTrabajo.Guardados);
    }

    [Fact]
    public async Task Si_no_puede_guardar_el_bloqueo_en_la_bitacora_lo_informa()
    {
        Pendiente();
        autenticador.IntentosParaBloquear = 1;
        var falla = new ErrorDeConflicto("falló");

        var error = (await new VerificarSegundoFactorManejador(Completar(new UnidadDeTrabajoFalsa(falla)), totp)
            .ManejarAsync(new VerificarSegundoFactor("000000"), default)).Error;

        Assert.Equal(falla, error);
    }

    [Fact]
    public async Task Con_la_cuenta_bloqueada_ni_el_codigo_correcto_abre_la_sesion()
    {
        Pendiente();
        var hasta = DateTimeOffset.UtcNow.AddMinutes(10);
        autenticador.Bloqueo = hasta;

        var error = (await Verificar().ManejarAsync(new VerificarSegundoFactor("123456"), default)).Error;

        Assert.Equal(new ErrorDeBloqueo(MensajesDeSesion.CuentaBloqueada, hasta), error);
        Assert.Empty(autenticador.Abiertas);
        Assert.Null(totp.Verificado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("12 34")]
    [InlineData("1234567")]
    public async Task Sin_6_digitos_responde_por_campo_sin_contar_el_intento(string? codigo)
    {
        Pendiente();

        var error = Assert.IsType<ErrorDeValidacion>(
            (await Verificar().ManejarAsync(new VerificarSegundoFactor(codigo), default)).Error);

        Assert.Equal([MensajesDeSegundoFactor.FormatoDeCodigo], error.Errores["codigo"]);
        Assert.Equal(0, autenticador.IntentosFallidos);
    }

    [Fact]
    public async Task Sin_inicio_pendiente_pide_volver_a_escribir_la_contrasena()
    {
        var error = (await Verificar().ManejarAsync(new VerificarSegundoFactor("123456"), default)).Error;

        Assert.Equal(new ErrorDeAutenticacion(MensajesDeSegundoFactor.InicioVencido), error);
    }

    [Fact]
    public async Task Si_le_quitaron_el_segundo_factor_mientras_tanto_no_entra()
    {
        var usuario = Pendiente();
        usuario.RestablecerSegundoFactor();

        var error = (await Verificar().ManejarAsync(new VerificarSegundoFactor("123456"), default)).Error;

        Assert.IsType<ErrorDeValidacion>(error);
        Assert.Empty(autenticador.Abiertas);
    }

    [Fact]
    public async Task Si_la_desactivaron_mientras_tanto_no_entra()
    {
        var usuario = Pendiente();
        usuario.Desactivar();

        var error = (await Verificar().ManejarAsync(new VerificarSegundoFactor("123456"), default)).Error;

        Assert.Equal(new ErrorDeAcceso(MensajesDeSesion.CuentaDesactivada), error);
        Assert.Empty(autenticador.Abiertas);
    }

    [Fact]
    public async Task Si_le_quitaron_el_acceso_a_la_empresa_mientras_tanto_no_entra()
    {
        Pendiente();
        membresias.Guardadas[0].Desactivar();

        var error = (await Verificar().ManejarAsync(new VerificarSegundoFactor("123456"), default)).Error;

        Assert.Equal(new ErrorDeAcceso(MensajesDeSesion.SinEmpresa), error);
    }

    [Fact]
    public async Task Sin_membresia_en_la_empresa_no_entra()
    {
        Pendiente();
        membresias.Guardadas.Clear();

        var error = (await Verificar().ManejarAsync(new VerificarSegundoFactor("123456"), default)).Error;

        Assert.Equal(new ErrorDeAcceso(MensajesDeSesion.SinEmpresa), error);
    }

    [Fact]
    public async Task Si_no_pudo_guardar_no_abre_la_sesion()
    {
        Pendiente();
        var falla = new ErrorDeConflicto("falló");

        var error = (await new VerificarSegundoFactorManejador(Completar(new UnidadDeTrabajoFalsa(falla)), totp)
            .ManejarAsync(new VerificarSegundoFactor("123456"), default)).Error;

        Assert.Equal(falla, error);
        Assert.Empty(autenticador.Abiertas);
    }

    [Fact]
    public async Task Un_codigo_de_recuperacion_abre_la_sesion_y_no_sirve_dos_veces()
    {
        var usuario = Pendiente();

        var primera = await Recuperar().ManejarAsync(new UsarCodigoDeRecuperacion(" dos "), default);
        var segunda = await Recuperar().ManejarAsync(new UsarCodigoDeRecuperacion("dos"), default);

        Assert.True(primera.EsExito);
        var error = Assert.IsType<ErrorDeValidacion>(segunda.Error);
        Assert.Equal(["El código de recuperación no es correcto o ya se usó."], error.Errores["codigo"]);
        Assert.Equal(["cifrado:uno", "cifrado:tres"], usuario.CodigosDeRecuperacion);
        Assert.Single(autenticador.Abiertas);
        Assert.Equal(1, autenticador.IntentosFallidos);
    }

    [Fact]
    public async Task RF_NUC_05_el_inicio_con_codigo_de_recuperacion_registra_cuantos_quedan()
    {
        var usuario = Pendiente();

        await Recuperar().ManejarAsync(new UsarCodigoDeRecuperacion("dos"), default);

        Assert.Equal(
            [new RegistroPedido("sesion.iniciada", "usuario", usuario.Id, null,
                """{"metodo":"CodigoDeRecuperacion","codigosDeRecuperacionRestantes":2}""", empresaId)],
            bitacora.Bitacora.Registros);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Sin_codigo_de_recuperacion_responde_por_campo(string? codigo)
    {
        Pendiente();

        var error = Assert.IsType<ErrorDeValidacion>(
            (await Recuperar().ManejarAsync(new UsarCodigoDeRecuperacion(codigo), default)).Error);

        Assert.Equal(["Escribe uno de tus códigos de recuperación."], error.Errores["codigo"]);
        Assert.Equal(0, autenticador.IntentosFallidos);
    }
}

/// <summary>Comando <c>restablecer-segundo-factor</c> del Worker.</summary>
public sealed class RestablecerSegundoFactorManejadorTests
{
    private readonly UsuariosEnMemoria usuarios = new();
    private readonly MembresiasEnMemoria membresias = new();
    private readonly UnidadDeTrabajoFalsa unidadDeTrabajo = new();
    private readonly EmpresasEnMemoria empresas = new();
    private readonly BitacoraEnMemoria bitacora;
    private readonly Guid empresaId = Guid.CreateVersion7();

    public RestablecerSegundoFactorManejadorTests() => bitacora = new BitacoraEnMemoria(empresas);

    private RestablecerSegundoFactorManejador Manejador(UnidadDeTrabajoFalsa? unidad = null) =>
        new(usuarios, membresias, empresas, bitacora, unidad ?? unidadDeTrabajo);

    private Usuario Persona()
    {
        var usuario = Crear.ConSegundoFactor();
        usuarios.Agregar(usuario);
        membresias.Agregar(empresaId, usuario.Id, Plantilla.Direccion);
        return usuario;
    }

    [Fact]
    public async Task Quita_el_segundo_factor_de_la_persona_con_ese_correo()
    {
        var usuario = Persona();

        var restablecido = (await Manejador().ManejarAsync(new RestablecerSegundoFactor(" ANA@empresa.mx"), default)).Valor;

        Assert.Equal(new SegundoFactorRestablecido("ana@empresa.mx"), restablecido);
        Assert.False(usuario.SegundoFactorActivo);
        Assert.Equal(usuario.Id, usuarios.UsuarioActivado);
        Assert.Equal(1, unidadDeTrabajo.Guardados);
    }

    [Fact]
    public async Task RF_NUC_05_queda_en_la_bitacora_de_su_empresa_con_antes_y_despues()
    {
        var usuario = Persona();

        await Manejador().ManejarAsync(new RestablecerSegundoFactor("ana@empresa.mx"), default);

        Assert.Equal(
            [new RegistroPedido(
                "segundo-factor.restablecido",
                "usuario",
                usuario.Id,
                """{"activo":true,"codigosDeRecuperacionRestantes":3}""",
                """{"activo":false,"codigosDeRecuperacionRestantes":0}""",
                empresaId)],
            bitacora.Registros);
    }

    [Fact]
    public async Task Sin_membresia_activa_no_lo_restablece_porque_no_hay_bitacora_donde_registrarlo()
    {
        var usuario = Persona();
        membresias.Guardadas[0].Desactivar();

        var error = (await Manejador().ManejarAsync(new RestablecerSegundoFactor("ana@empresa.mx"), default)).Error;

        Assert.Equal(
            new ErrorDeRegla("ana@empresa.mx no tiene acceso activo a ninguna empresa: no hay bitácora donde registrar "
                + "el cambio, y sin acceso tampoco puede entrar."),
            error);
        Assert.True(usuario.SegundoFactorActivo);
        Assert.Empty(bitacora.Registros);
        Assert.Equal(0, unidadDeTrabajo.Guardados);
    }

    [Fact]
    public async Task Con_un_correo_invalido_o_desconocido_no_hace_nada()
    {
        var invalido = (await Manejador().ManejarAsync(new RestablecerSegundoFactor("ana"), default)).Error;
        var desconocido = (await Manejador().ManejarAsync(new RestablecerSegundoFactor("nadie@empresa.mx"), default)).Error;

        Assert.IsType<ErrorDeValidacion>(invalido);
        Assert.Equal(new ErrorNoEncontrado("No existe una persona con el correo nadie@empresa.mx."), desconocido);
        Assert.Equal(0, unidadDeTrabajo.Guardados);
    }

    [Fact]
    public async Task Informa_si_no_pudo_guardar()
    {
        Persona();
        var falla = new ErrorDeConflicto("falló");

        var error = (await Manejador(new UnidadDeTrabajoFalsa(falla))
            .ManejarAsync(new RestablecerSegundoFactor("ana@empresa.mx"), default)).Error;

        Assert.Equal(falla, error);
    }
}
