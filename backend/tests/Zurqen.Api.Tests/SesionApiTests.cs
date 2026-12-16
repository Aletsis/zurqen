using System.Net.Http.Json;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Api.Seguridad;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Infraestructura.Autenticacion;
using static Zurqen.Api.Tests.Sesiones;

namespace Zurqen.Api.Tests;

/// <summary>Reloj que solo avanza cuando la prueba lo pide.</summary>
public sealed class RelojFalso : TimeProvider
{
    private DateTimeOffset ahora = DateTimeOffset.UtcNow;

    public override DateTimeOffset GetUtcNow() => ahora;

    public void Avanzar(TimeSpan tiempo) => ahora += tiempo;
}

/// <summary>La API con un reloj falso para la cookie y el sello de seguridad.</summary>
public sealed class FabricaConReloj : ZurqenApiFactory
{
    public RelojFalso Reloj { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(Reloj));
    }
}

/// <summary>RF-NUC-01 y RNF-SEG-04 de punta a punta: cookie, bloqueo, inactividad y contraseña temporal.</summary>
public sealed class SesionApiTests(ZurqenApiFactory fabrica) : IClassFixture<ZurqenApiFactory>
{
    private const string Series = "/api/v1/nucleo/series";

    private static async Task<ProblemDetails> Problema(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>(Json))!;

    [Fact]
    public async Task Con_la_contrasena_temporal_entra_y_ve_su_sesion()
    {
        var persona = await CrearEmpresaConDireccion(fabrica);
        var cliente = Cliente(fabrica);

        var inicio = await LeerInicio(
            await IniciarSesion(cliente, persona.Correo.ToUpperInvariant(), persona.ContrasenaTemporal));
        var sesion = await cliente.GetFromJsonAsync<SesionDto>(Sesion, Json);

        Assert.False(inicio.RequiereSegundoFactor);
        Assert.Equal(new UsuarioDeSesionDto(persona.UsuarioId, persona.Correo, "Ana Dirección"), sesion!.Usuario);
        Assert.Equal(persona.EmpresaId, sesion.Empresa.Id);
        Assert.Equal("EMPRESA API", sesion.Empresa.RazonSocial);
        Assert.Equal("Dirección", Assert.Single(sesion.Funciones).Nombre);
        Assert.True(sesion.DebeCambiarContrasena);
    }

    [Fact]
    public async Task La_cookie_es_HttpOnly_y_SameSite_Strict()
    {
        var persona = await CrearEmpresaConDireccion(fabrica);

        var inicio = await IniciarSesion(Cliente(fabrica), persona.Correo, persona.ContrasenaTemporal);

        var cookie = Assert.Single(inicio.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{RegistroDeAutenticacion.NombreDeCookie}=", cookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=strict", cookie);
        Assert.DoesNotContain("expires", cookie);
    }

    [Fact]
    public async Task Con_contrasena_temporal_solo_puede_cambiarla()
    {
        var persona = await CrearEmpresaConDireccion(fabrica);
        var cliente = Cliente(fabrica);
        await IniciarSesion(cliente, persona.Correo, persona.ContrasenaTemporal);

        var bloqueada = await cliente.GetAsync(Series);
        var activacion = await cliente.PostAsync(Activacion, null);
        var cambio = await CambiarContrasena(cliente, persona.ContrasenaTemporal, ContrasenaDefinitiva);
        var despues = await cliente.GetAsync(Series);
        var sesion = await cliente.GetFromJsonAsync<SesionDto>(Sesion, Json);

        Assert.Equal(HttpStatusCode.Forbidden, bloqueada.StatusCode);
        Assert.Equal("Cambia tu contraseña temporal antes de continuar.", (await Problema(bloqueada)).Detail);
        Assert.Equal(HttpStatusCode.Forbidden, activacion.StatusCode);
        Assert.Equal("Cambia tu contraseña temporal antes de continuar.", (await Problema(activacion)).Detail);
        Assert.Equal(HttpStatusCode.NoContent, cambio.StatusCode);
        // Dirección sigue limitada hasta activar el segundo factor (RF-NUC-02).
        Assert.Equal(HttpStatusCode.Forbidden, despues.StatusCode);
        Assert.Equal(MensajesDeSegundoFactor.Obligatorio, (await Problema(despues)).Detail);
        Assert.False(sesion!.DebeCambiarContrasena);
    }

    [Fact]
    public async Task Despues_de_cambiarla_entra_con_la_nueva_y_no_con_la_temporal()
    {
        var (_, persona) = await ConSesion(fabrica);

        var conTemporal = await IniciarSesion(Cliente(fabrica), persona.Correo, persona.ContrasenaTemporal);
        var conNueva = await LeerInicio(await IniciarSesion(Cliente(fabrica), persona.Correo, ContrasenaDefinitiva));

        Assert.Equal(HttpStatusCode.Unauthorized, conTemporal.StatusCode);
        Assert.True(conNueva.RequiereSegundoFactor);
    }

    [Fact]
    public async Task Cambiar_la_contrasena_valida_la_actual_y_la_nueva()
    {
        var (cliente, _) = await ConSesion(fabrica);

        var incorrecta = await CambiarContrasena(cliente, "no es la actual", "otra frase bastante larga");
        var corta = await CambiarContrasena(cliente, ContrasenaDefinitiva, "corta");

        Assert.Equal(HttpStatusCode.BadRequest, incorrecta.StatusCode);
        var errores = (await incorrecta.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Json))!.Errors;
        Assert.Equal(["La contraseña actual no es correcta."], errores["contrasenaActual"]);
        var deCorta = (await corta.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Json))!.Errors;
        Assert.Equal(["La contraseña debe tener al menos 12 caracteres."], deCorta["contrasenaNueva"]);
    }

    [Fact]
    public async Task Correo_desconocido_y_contrasena_incorrecta_dan_el_mismo_mensaje()
    {
        var persona = await CrearEmpresaConDireccion(fabrica);

        var desconocido = await IniciarSesion(Cliente(fabrica), $"nadie-{Guid.NewGuid():N}@prueba.mx", "lo que sea aquí");
        var incorrecta = await IniciarSesion(Cliente(fabrica), persona.Correo, "no es la contraseña");

        Assert.Equal(HttpStatusCode.Unauthorized, desconocido.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, incorrecta.StatusCode);
        Assert.Equal("El correo o la contraseña no son correctos.", (await Problema(desconocido)).Detail);
        Assert.Equal("El correo o la contraseña no son correctos.", (await Problema(incorrecta)).Detail);
    }

    [Fact]
    public async Task Sin_correo_ni_contrasena_responde_400_por_campo()
    {
        var respuesta = await IniciarSesion(Cliente(fabrica), "", "");

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        var errores = (await respuesta.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Json))!.Errors;
        Assert.Equal(["Escribe tu correo."], errores["correo"]);
        Assert.Equal(["Escribe tu contraseña."], errores["contrasena"]);
    }

    [Fact]
    public async Task El_quinto_intento_fallido_bloquea_la_cuenta_15_minutos()
    {
        var persona = await CrearEmpresaConDireccion(fabrica);
        var cliente = Cliente(fabrica);

        for (var i = 1; i < RegistroDeAutenticacion.IntentosAntesDelBloqueo; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await IniciarSesion(cliente, persona.Correo, "mala contraseña")).StatusCode);
        }

        var antes = DateTimeOffset.UtcNow;
        var quinto = await IniciarSesion(cliente, persona.Correo, "mala contraseña");
        var conLaCorrecta = await IniciarSesion(cliente, persona.Correo, persona.ContrasenaTemporal);

        Assert.Equal(HttpStatusCode.Locked, quinto.StatusCode);
        var problema = await quinto.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            "Tu cuenta está bloqueada por demasiados intentos fallidos. Espera unos minutos y vuelve a intentarlo.",
            problema.GetProperty("detail").GetString());
        var desbloqueo = problema.GetProperty("desbloqueoEn").GetDateTimeOffset();
        Assert.InRange(desbloqueo, antes.AddMinutes(15).AddSeconds(-1), DateTimeOffset.UtcNow.AddMinutes(15).AddSeconds(1));
        Assert.Equal(HttpStatusCode.Locked, conLaCorrecta.StatusCode);
    }

    [Fact]
    public async Task Un_inicio_correcto_reinicia_los_intentos_fallidos()
    {
        var persona = await CrearEmpresaConDireccion(fabrica);
        var cliente = Cliente(fabrica);
        for (var i = 1; i < RegistroDeAutenticacion.IntentosAntesDelBloqueo; i++)
        {
            await IniciarSesion(cliente, persona.Correo, "mala contraseña");
        }

        await IniciarSesion(cliente, persona.Correo, persona.ContrasenaTemporal);
        var despues = await IniciarSesion(cliente, persona.Correo, "mala contraseña");

        Assert.Equal(HttpStatusCode.Unauthorized, despues.StatusCode);
    }

    [Fact]
    public async Task Sin_membresia_activa_no_puede_entrar()
    {
        var persona = await CrearEmpresaConDireccion(fabrica);
        await using (var db = Contexto(persona.EmpresaId))
        {
            await db.Membresias.Where(m => m.UsuarioId == persona.UsuarioId)
                .ExecuteUpdateAsync(m => m.SetProperty(x => x.Activa, false));
        }

        var respuesta = await IniciarSesion(Cliente(fabrica), persona.Correo, persona.ContrasenaTemporal);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal(MensajesDeSesion.SinEmpresa, (await Problema(respuesta)).Detail);
    }

    [Fact]
    public async Task Una_persona_desactivada_no_puede_entrar()
    {
        var persona = await CrearEmpresaConDireccion(fabrica);
        await using (var db = Contexto(persona.EmpresaId))
        {
            await db.Usuarios.Where(u => u.Id == persona.UsuarioId)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Activo, false));
        }

        var respuesta = await IniciarSesion(Cliente(fabrica), persona.Correo, persona.ContrasenaTemporal);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal(MensajesDeSesion.CuentaDesactivada, (await Problema(respuesta)).Detail);
    }

    [Fact]
    public async Task Si_desactivan_su_membresia_la_sesion_deja_de_valer()
    {
        var (cliente, persona) = await ConSesion(fabrica);
        await using (var db = Contexto(persona.EmpresaId))
        {
            await db.Membresias.Where(m => m.UsuarioId == persona.UsuarioId)
                .ExecuteUpdateAsync(m => m.SetProperty(x => x.Activa, false));
        }

        var respuesta = await cliente.GetAsync(Sesion);
        var despues = await cliente.GetAsync(Sesion);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Equal(MensajesDeSesion.SesionNoValida, (await Problema(respuesta)).Detail);
        Assert.Equal("Inicia sesión para continuar.", (await Problema(despues)).Detail);
    }

    [Fact]
    public async Task Cerrar_sesion_borra_la_cookie_y_se_puede_repetir()
    {
        var (cliente, _) = await ConSesion(fabrica);

        var cierre = await cliente.DeleteAsync(Sesion);
        var otraVez = await cliente.DeleteAsync(Sesion);
        var despues = await cliente.GetAsync(Sesion);

        Assert.Equal(HttpStatusCode.NoContent, cierre.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, otraVez.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, despues.StatusCode);
    }

    [Fact]
    public async Task Cada_persona_solo_ve_su_propia_sesion_y_su_empresa()
    {
        var (clienteA, a) = await ConSesion(fabrica);
        var (clienteB, b) = await ConSesion(fabrica);

        var sesionA = await clienteA.GetFromJsonAsync<SesionDto>(Sesion, Json);
        var sesionB = await clienteB.GetFromJsonAsync<SesionDto>(Sesion, Json);

        Assert.Equal((a.UsuarioId, a.EmpresaId), (sesionA!.Usuario.Id, sesionA.Empresa.Id));
        Assert.Equal((b.UsuarioId, b.EmpresaId), (sesionB!.Usuario.Id, sesionB.Empresa.Id));
    }

    [Fact]
    public async Task Sin_el_encabezado_X_Zurqen_se_rechazan_los_cambios()
    {
        var persona = await CrearEmpresaConDireccion(fabrica);
        var sinEncabezado = fabrica.CreateClient();

        var respuesta = await sinEncabezado.PostAsJsonAsync(
            Sesion, new IniciarSesion(persona.Correo, persona.ContrasenaTemporal), Json);
        var lectura = await sinEncabezado.GetAsync("/health");

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal(EncabezadoAntiCsrfMiddleware.Mensaje, (await Problema(respuesta)).Detail);
        Assert.Equal(HttpStatusCode.OK, lectura.StatusCode);
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task Todo_metodo_que_cambia_estado_exige_X_Zurqen(string metodo)
    {
        var respuesta = await fabrica.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(metodo), Sesion));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("HEAD")]
    [InlineData("OPTIONS")]
    public async Task Los_metodos_de_lectura_no_exigen_X_Zurqen(string metodo)
    {
        var respuesta = await fabrica.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(metodo), Sesion));

        Assert.NotEqual(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Fuera_de_api_no_se_exige_X_Zurqen()
    {
        var respuesta = await fabrica.CreateClient().PostAsync("/no-existe", null);

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }
}

/// <summary>RNF-SEG-04: la sesión se cierra a los 60 minutos de inactividad; usarla la renueva.</summary>
public sealed class InactividadApiTests(FabricaConReloj fabrica) : IClassFixture<FabricaConReloj>
{
    [Fact]
    public async Task La_sesion_se_renueva_con_el_uso_y_vence_tras_60_minutos_sin_uso()
    {
        var (cliente, _) = await ConSesion(fabrica);

        fabrica.Reloj.Avanzar(TimeSpan.FromMinutes(40));
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync(Sesion)).StatusCode);
        fabrica.Reloj.Avanzar(TimeSpan.FromMinutes(40));
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync(Sesion)).StatusCode);
        fabrica.Reloj.Avanzar(TimeSpan.FromMinutes(61));

        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync(Sesion)).StatusCode);
    }

    [Fact]
    public async Task Cambiar_la_contrasena_cierra_las_otras_sesiones_de_la_persona()
    {
        var (primera, persona) = await ConSesion(fabrica);
        fabrica.Reloj.Avanzar(TimeSpan.FromSeconds(AutenticadorTotp.SegundosPorPaso));
        var segunda = await EntrarConSegundoFactor(fabrica, persona);

        await CambiarContrasena(primera, ContrasenaDefinitiva, "otra contraseña definitiva");
        fabrica.Reloj.Avanzar(RegistroDeAutenticacion.RevisionDelSello + TimeSpan.FromMinutes(1));

        Assert.Equal(HttpStatusCode.OK, (await primera.GetAsync(Sesion)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await segunda.GetAsync(Sesion)).StatusCode);
    }

    [Fact]
    public async Task Al_revisar_el_sello_conserva_la_empresa_y_la_contrasena_temporal()
    {
        var persona = await CrearEmpresaConDireccion(fabrica);
        var cliente = Cliente(fabrica);
        await IniciarSesion(cliente, persona.Correo, persona.ContrasenaTemporal);

        fabrica.Reloj.Avanzar(RegistroDeAutenticacion.RevisionDelSello + TimeSpan.FromMinutes(1));
        var sesion = await cliente.GetFromJsonAsync<SesionDto>(Sesion, Json);
        var series = await cliente.GetAsync("/api/v1/nucleo/series");

        Assert.Equal(persona.EmpresaId, sesion!.Empresa.Id);
        Assert.Equal(HttpStatusCode.Forbidden, series.StatusCode);
    }

    [Fact]
    public async Task Con_una_cookie_que_ya_no_vale_puede_entrar_con_otra_cuenta()
    {
        var (anterior, persona) = await ConSesion(fabrica);
        await using (var alcance = fabrica.Services.CreateAsyncScope())
        {
            await alcance.ServiceProvider
                .GetRequiredService<IManejador<RestablecerContrasena, ContrasenaRestablecida>>()
                .ManejarAsync(new(persona.Correo), default);
        }

        var otra = await CrearEmpresaConDireccion(fabrica);
        fabrica.Reloj.Avanzar(RegistroDeAutenticacion.RevisionDelSello + TimeSpan.FromMinutes(1));
        var inicio = await IniciarSesion(anterior, otra.Correo, otra.ContrasenaTemporal);
        var sesion = await anterior.GetFromJsonAsync<SesionDto>(Sesion, Json);

        Assert.Equal(HttpStatusCode.OK, inicio.StatusCode);
        Assert.Equal(otra.UsuarioId, sesion!.Usuario.Id);
    }
}

/// <summary>Límite de peticiones por IP al iniciar sesión.</summary>
public sealed class LimiteDeIntentosApiTests
{
    [Fact]
    public async Task Pasado_el_limite_por_minuto_responde_429()
    {
        await using var fabrica = new FabricaDeApi("Development", intentosPorMinuto: 2);
        var cliente = Cliente(fabrica);

        await IniciarSesion(cliente, "a@prueba.mx", "lo que sea aquí");
        await IniciarSesion(cliente, "a@prueba.mx", "lo que sea aquí");
        var tercero = await IniciarSesion(cliente, "a@prueba.mx", "lo que sea aquí");

        Assert.Equal(HttpStatusCode.TooManyRequests, tercero.StatusCode);
        var problema = (await tercero.Content.ReadFromJsonAsync<ProblemDetails>())!;
        Assert.Equal("Demasiados intentos", problema.Title);
        Assert.Equal(RegistroDeAutenticacion.MensajeDeLimite, problema.Detail);
    }

    [Fact]
    public async Task Sin_configurar_el_limite_es_de_10_por_minuto()
    {
        await using var fabrica = new FabricaSinLimite();
        var cliente = Cliente(fabrica);

        for (var i = 0; i < 10; i++)
        {
            Assert.NotEqual(HttpStatusCode.TooManyRequests, (await IniciarSesion(cliente, "", "")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await IniciarSesion(cliente, "", "")).StatusCode);
    }

    private sealed class FabricaSinLimite : Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:Zurqen", ZurqenApiFactory.ConnectionString);
        }
    }
}

/// <summary>RNF-SEG-01: fuera de desarrollo la cookie solo viaja por HTTPS.</summary>
public sealed class CookieEnProduccionTests
{
    [Fact]
    public async Task Fuera_de_desarrollo_la_cookie_es_Secure()
    {
        await using var produccion = new FabricaDeApi("Production");
        var persona = await CrearEmpresaConDireccion(produccion);

        var inicio = await IniciarSesion(
            Cliente(produccion, "https://localhost"), persona.Correo, persona.ContrasenaTemporal);

        Assert.Equal(HttpStatusCode.OK, inicio.StatusCode);
        Assert.Contains("secure", Assert.Single(inicio.Headers.GetValues("Set-Cookie")));
    }
}
