using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Aplicacion.SegundoFactor;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Infraestructura.Autenticacion;
using static Zurqen.Api.Tests.Sesiones;

namespace Zurqen.Api.Tests;

/// <summary>
/// RF-NUC-02 de punta a punta, con un reloj falso: activar con QR, verificar al entrar, códigos de recuperación,
/// obligatorio para Dirección y bloqueo compartido con la contraseña (RNF-SEG-04).
/// </summary>
public sealed class SegundoFactorApiTests(FabricaConReloj fabrica) : IClassFixture<FabricaConReloj>
{
    private const string Series = "/api/v1/nucleo/series";

    private static async Task<ProblemDetails> Problema(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>(Json))!;

    private static async Task<string[]> ErroresDelCodigo(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Json))!.Errors["codigo"];

    /// <summary>Dirección con su contraseña ya cambiada, todavía sin segundo factor.</summary>
    private async Task<(HttpClient Cliente, PersonaDePrueba Persona)> DireccionSinSegundoFactor()
    {
        var persona = await CrearEmpresaConDireccion(fabrica);
        var cliente = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(cliente, persona.Correo, persona.ContrasenaTemporal));
        Exigir(await CambiarContrasena(cliente, persona.ContrasenaTemporal, ContrasenaDefinitiva), HttpStatusCode.NoContent);
        return (cliente, persona);
    }

    /// <summary>Que el siguiente código de la app caiga en otro paso de 30 segundos.</summary>
    private void SiguientePaso() => fabrica.Reloj.Avanzar(TimeSpan.FromSeconds(AutenticadorTotp.SegundosPorPaso));

    [Fact]
    public async Task Direccion_sin_segundo_factor_solo_puede_activarlo()
    {
        var (cliente, _) = await DireccionSinSegundoFactor();

        var series = await cliente.GetAsync(Series);
        var sesion = await cliente.GetFromJsonAsync<SesionDto>(Sesion, Json);

        Assert.Equal(HttpStatusCode.Forbidden, series.StatusCode);
        Assert.Equal(
            "Tu función exige el segundo factor. Actívalo con una app de autenticación antes de continuar.",
            (await Problema(series)).Detail);
        Assert.Equal(new SegundoFactorDeSesionDto(false, true, true, 0), sesion!.SegundoFactor);
    }

    [Fact]
    public async Task Al_activarlo_recibe_la_uri_y_10_codigos_y_ya_puede_usar_todo()
    {
        var (cliente, persona) = await DireccionSinSegundoFactor();

        var inicio = await cliente.PostAsync(Activacion, null);
        var activacion = (await inicio.Content.ReadFromJsonAsync<ActivacionIniciada>(Json))!;
        var app = SegundoFactorDePrueba.DesdeUri(activacion.Uri, fabrica.Reloj);
        var confirmacion = await cliente.PostAsJsonAsync(Confirmacion, new ConfirmarActivacion(app.NuevoCodigo()), Json);
        var confirmada = (await confirmacion.Content.ReadFromJsonAsync<ActivacionConfirmada>(Json))!;
        var series = await cliente.GetAsync(Series);
        var sesion = await cliente.GetFromJsonAsync<SesionDto>(Sesion, Json);

        Assert.Equal(HttpStatusCode.OK, inicio.StatusCode);
        Assert.Equal(
            $"otpauth://totp/ZURQEN:{Uri.EscapeDataString(persona.Correo)}?secret={activacion.Clave}"
            + "&issuer=ZURQEN&algorithm=SHA1&digits=6&period=30",
            activacion.Uri);
        Assert.Matches("^[A-Z2-7]{32}$", activacion.Clave);
        Assert.Equal(HttpStatusCode.OK, confirmacion.StatusCode);
        Assert.Equal(10, confirmada.CodigosDeRecuperacion.Distinct().Count());
        Assert.All(confirmada.CodigosDeRecuperacion, c => Assert.Matches("^[a-z2-9]{5}-[a-z2-9]{5}$", c));
        Assert.Equal(HttpStatusCode.OK, series.StatusCode);
        Assert.Equal(new SegundoFactorDeSesionDto(true, true, false, 10), sesion!.SegundoFactor);
    }

    [Fact]
    public async Task Otra_activacion_cambia_la_clave_y_la_anterior_deja_de_servir()
    {
        var (cliente, _) = await DireccionSinSegundoFactor();

        var primera = (await (await cliente.PostAsync(Activacion, null)).Content
            .ReadFromJsonAsync<ActivacionIniciada>(Json))!;
        var segunda = (await (await cliente.PostAsync(Activacion, null)).Content
            .ReadFromJsonAsync<ActivacionIniciada>(Json))!;
        var conLaPrimera = await cliente.PostAsJsonAsync(
            Confirmacion, new ConfirmarActivacion(SegundoFactorDePrueba.DesdeUri(primera.Uri, fabrica.Reloj).NuevoCodigo()), Json);

        Assert.NotEqual(primera.Clave, segunda.Clave);
        Assert.Equal(HttpStatusCode.BadRequest, conLaPrimera.StatusCode);
        Assert.Equal([MensajesDeSegundoFactor.CodigoIncorrecto], await ErroresDelCodigo(conLaPrimera));
    }

    [Fact]
    public async Task Ya_activo_no_se_puede_activar_otra_vez()
    {
        var (cliente, _) = await ConSesion(fabrica);

        var respuesta = await cliente.PostAsync(Activacion, null);

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Equal("Ya tienes activado el segundo factor.", (await Problema(respuesta)).Detail);
    }

    [Fact]
    public async Task Confirmar_sin_haber_iniciado_la_activacion_responde_422()
    {
        var (cliente, _) = await DireccionSinSegundoFactor();

        var respuesta = await cliente.PostAsJsonAsync(Confirmacion, new ConfirmarActivacion("123456"), Json);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
        Assert.Equal(MensajesDeSegundoFactor.SinActivacion, (await Problema(respuesta)).Detail);
    }

    [Fact]
    public async Task Sin_sesion_no_se_puede_activar()
    {
        var activar = await Cliente(fabrica).PostAsync(Activacion, null);
        var confirmar = await Cliente(fabrica).PostAsJsonAsync(Confirmacion, new ConfirmarActivacion("123456"), Json);

        Assert.Equal(HttpStatusCode.Unauthorized, activar.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, confirmar.StatusCode);
    }

    [Fact]
    public async Task Con_segundo_factor_la_contrasena_no_basta_para_tener_sesion()
    {
        var (_, persona) = await ConSesion(fabrica);
        var cliente = Cliente(fabrica);

        var inicio = await IniciarSesion(cliente, persona.Correo, ContrasenaDefinitiva);
        var cookies = inicio.Headers.GetValues("Set-Cookie").ToList();
        var sinCodigo = await cliente.GetAsync(Sesion);
        SiguientePaso();
        var verificacion = await Verificar(cliente, persona.SegundoFactor!.NuevoCodigo());
        var conCodigo = await cliente.GetFromJsonAsync<SesionDto>(Sesion, Json);

        Assert.True((await LeerInicio(inicio)).RequiereSegundoFactor);
        var pendiente = Assert.Single(cookies, c => c.StartsWith($"{RegistroDeAutenticacion.NombreDeCookieDelSegundoFactor}="));
        Assert.Contains("httponly", pendiente);
        Assert.Contains("samesite=strict", pendiente);
        Assert.Equal(HttpStatusCode.Unauthorized, sinCodigo.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, verificacion.StatusCode);
        Assert.Contains(verificacion.Headers.GetValues("Set-Cookie"),
            c => c.StartsWith($"{RegistroDeAutenticacion.NombreDeCookieDelSegundoFactor}=;"));
        Assert.Equal(persona.UsuarioId, conCodigo!.Usuario.Id);
        Assert.Equal(persona.EmpresaId, conCodigo.Empresa.Id);
    }

    [Fact]
    public async Task Un_codigo_ya_usado_no_sirve_otra_vez()
    {
        var (_, persona) = await ConSesion(fabrica);
        SiguientePaso();
        var codigo = persona.SegundoFactor!.NuevoCodigo();
        var primero = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(primero, persona.Correo, ContrasenaDefinitiva));
        Exigir(await Verificar(primero, codigo), HttpStatusCode.NoContent);

        var segundo = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(segundo, persona.Correo, ContrasenaDefinitiva));
        var repetido = await Verificar(segundo, codigo);

        Assert.Equal(HttpStatusCode.BadRequest, repetido.StatusCode);
        Assert.Equal(["El código no es correcto o ya se usó. Escribe el que muestra tu app ahora."],
            await ErroresDelCodigo(repetido));
        Assert.Equal(HttpStatusCode.Unauthorized, (await segundo.GetAsync(Sesion)).StatusCode);
    }

    [Fact]
    public async Task Un_codigo_vencido_no_sirve()
    {
        var (_, persona) = await ConSesion(fabrica);
        SiguientePaso();
        var codigo = persona.SegundoFactor!.NuevoCodigo();
        var cliente = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(cliente, persona.Correo, ContrasenaDefinitiva));

        fabrica.Reloj.Avanzar(TimeSpan.FromSeconds(2 * AutenticadorTotp.SegundosPorPaso));
        var vencido = await Verificar(cliente, codigo);

        Assert.Equal(HttpStatusCode.BadRequest, vencido.StatusCode);
        Assert.Equal([MensajesDeSegundoFactor.CodigoIncorrecto], await ErroresDelCodigo(vencido));
    }

    [Fact]
    public async Task El_inicio_pendiente_vence_a_los_5_minutos()
    {
        var (_, persona) = await ConSesion(fabrica);
        var cliente = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(cliente, persona.Correo, ContrasenaDefinitiva));

        fabrica.Reloj.Avanzar(RegistroDeAutenticacion.InicioPendiente + TimeSpan.FromSeconds(1));
        var respuesta = await Verificar(cliente, persona.SegundoFactor!.NuevoCodigo());

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Equal(
            "Pasó demasiado tiempo desde que escribiste tu contraseña. Inicia sesión de nuevo.",
            (await Problema(respuesta)).Detail);
    }

    [Fact]
    public async Task Si_cambian_sus_credenciales_mientras_tanto_el_inicio_pendiente_vence()
    {
        var (_, persona) = await ConSesion(fabrica);
        var cliente = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(cliente, persona.Correo, ContrasenaDefinitiva));
        await using (var alcance = fabrica.Services.CreateAsyncScope())
        {
            await alcance.ServiceProvider
                .GetRequiredService<IManejador<RestablecerContrasena, ContrasenaRestablecida>>()
                .ManejarAsync(new(persona.Correo), default);
        }

        SiguientePaso();
        var respuesta = await Verificar(cliente, persona.SegundoFactor!.NuevoCodigo());

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Equal(MensajesDeSegundoFactor.InicioVencido, (await Problema(respuesta)).Detail);
    }

    [Fact]
    public async Task Sin_escribir_la_contrasena_antes_no_se_puede_verificar()
    {
        var verificar = await Verificar(Cliente(fabrica), "123456");
        var recuperar = await Recuperar(Cliente(fabrica), "abcde-fghjk");

        Assert.Equal(HttpStatusCode.Unauthorized, verificar.StatusCode);
        Assert.Equal(MensajesDeSegundoFactor.InicioVencido, (await Problema(verificar)).Detail);
        Assert.Equal(HttpStatusCode.Unauthorized, recuperar.StatusCode);
    }

    [Fact]
    public async Task Un_codigo_de_recuperacion_sirve_una_sola_vez()
    {
        var (_, persona) = await ConSesion(fabrica);
        var codigo = persona.SegundoFactor!.CodigosDeRecuperacion[0];

        var primero = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(primero, persona.Correo, ContrasenaDefinitiva));
        var usado = await Recuperar(primero, $" {codigo.ToUpperInvariant()} ");
        var sesion = await primero.GetFromJsonAsync<SesionDto>(Sesion, Json);

        var segundo = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(segundo, persona.Correo, ContrasenaDefinitiva));
        var otraVez = await Recuperar(segundo, codigo);

        Assert.Equal(HttpStatusCode.NoContent, usado.StatusCode);
        Assert.Equal(9, sesion!.SegundoFactor.CodigosDeRecuperacionRestantes);
        Assert.Equal(HttpStatusCode.BadRequest, otraVez.StatusCode);
        Assert.Equal(["El código de recuperación no es correcto o ya se usó."], await ErroresDelCodigo(otraVez));
    }

    [Fact]
    public async Task Los_codigos_equivocados_cuentan_para_el_bloqueo_y_la_contrasena_no_los_reinicia()
    {
        var (_, persona) = await ConSesion(fabrica);
        var cliente = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(cliente, persona.Correo, ContrasenaDefinitiva));
        for (var i = 1; i < RegistroDeAutenticacion.IntentosAntesDelBloqueo; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await Verificar(cliente, "000000")).StatusCode);
        }

        // Volver a escribir la contraseña no da más intentos para adivinar el código.
        await LeerInicio(await IniciarSesion(cliente, persona.Correo, ContrasenaDefinitiva));
        var quinto = await Verificar(cliente, "000000");
        var conLaContrasena = await IniciarSesion(Cliente(fabrica), persona.Correo, ContrasenaDefinitiva);

        Assert.Equal(HttpStatusCode.Locked, quinto.StatusCode);
        var problema = await quinto.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(MensajesDeSesion.CuentaBloqueada, problema.GetProperty("detail").GetString());
        // El bloqueo de Identity usa el reloj del sistema, no el TimeProvider de la fábrica.
        Assert.Equal(
            DateTimeOffset.UtcNow + RegistroDeAutenticacion.Bloqueo,
            problema.GetProperty("desbloqueoEn").GetDateTimeOffset(),
            TimeSpan.FromSeconds(5));
        Assert.Equal(HttpStatusCode.Locked, conLaContrasena.StatusCode);
    }

    [Fact]
    public async Task Con_la_cuenta_bloqueada_ni_el_codigo_correcto_entra()
    {
        var (_, persona) = await ConSesion(fabrica);
        var cliente = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(cliente, persona.Correo, ContrasenaDefinitiva));
        for (var i = 0; i < RegistroDeAutenticacion.IntentosAntesDelBloqueo; i++)
        {
            await Verificar(cliente, "000000");
        }

        SiguientePaso();
        var correcto = await Verificar(cliente, persona.SegundoFactor!.NuevoCodigo());

        Assert.Equal(HttpStatusCode.Locked, correcto.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync(Sesion)).StatusCode);
    }

    [Fact]
    public async Task Restablecerlo_cierra_sus_sesiones_y_al_entrar_debe_activarlo_de_nuevo()
    {
        var (anterior, persona) = await ConSesion(fabrica);
        await using (var alcance = fabrica.Services.CreateAsyncScope())
        {
            var restablecido = await alcance.ServiceProvider
                .GetRequiredService<IManejador<RestablecerSegundoFactor, SegundoFactorRestablecido>>()
                .ManejarAsync(new(persona.Correo), default);
            Assert.True(restablecido.EsExito);
        }

        // La regla se revisa en cada petición: sin esperar a que venza la cookie, ya no puede usar ZURQEN.
        var enseguida = await anterior.GetAsync(Series);
        fabrica.Reloj.Avanzar(RegistroDeAutenticacion.RevisionDelSello + TimeSpan.FromMinutes(1));
        var despues = await anterior.GetAsync(Sesion);
        var nuevo = Cliente(fabrica);
        var inicio = await LeerInicio(await IniciarSesion(nuevo, persona.Correo, ContrasenaDefinitiva));
        var series = await nuevo.GetAsync(Series);

        Assert.Equal(HttpStatusCode.Forbidden, enseguida.StatusCode);
        Assert.Equal(MensajesDeSegundoFactor.Obligatorio, (await Problema(enseguida)).Detail);
        Assert.Equal(HttpStatusCode.Unauthorized, despues.StatusCode);
        Assert.False(inicio.RequiereSegundoFactor);
        Assert.Equal(HttpStatusCode.Forbidden, series.StatusCode);
    }

    [Fact]
    public async Task Activarlo_cierra_las_otras_sesiones_de_la_persona()
    {
        var (primera, persona) = await DireccionSinSegundoFactor();
        var segunda = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(segunda, persona.Correo, ContrasenaDefinitiva));

        await ActivarSegundoFactor(fabrica, primera);
        fabrica.Reloj.Avanzar(RegistroDeAutenticacion.RevisionDelSello + TimeSpan.FromMinutes(1));

        Assert.Equal(HttpStatusCode.OK, (await primera.GetAsync(Series)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await segunda.GetAsync(Sesion)).StatusCode);
    }
}
