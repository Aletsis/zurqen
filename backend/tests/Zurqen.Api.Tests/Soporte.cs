using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Api.Seguridad;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Infraestructura.Autenticacion;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Api.Tests;

/// <summary>La API en Development contra zurqen_test, con un límite de intentos que no estorbe a las pruebas.</summary>
public class ZurqenApiFactory : WebApplicationFactory<Program>
{
    public static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("ZURQEN_TEST_CS")
        ?? "Host=localhost;Database=zurqen_test;Username=zurqen_app;Password=zurqen_app_dev";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Zurqen", ConnectionString);
        builder.UseSetting(RegistroDeAutenticacion.ClaveDeLimitePorMinuto, "10000");
    }
}

/// <summary>Una persona de Dirección recién dada de alta con su empresa, como lo hace el Worker.</summary>
public sealed record PersonaDePrueba(Guid EmpresaId, Guid UsuarioId, string Correo, string ContrasenaTemporal);

internal static class Sesiones
{
    public const string Sesion = "/api/v1/nucleo/sesion";
    public const string Contrasena = "/api/v1/nucleo/sesion/contrasena";
    public const string ContrasenaDefinitiva = "mi contraseña definitiva";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Cliente como el de la aplicación web: guarda la cookie y manda el encabezado anti-CSRF.</summary>
    public static HttpClient Cliente(WebApplicationFactory<Program> fabrica, string direccion = "http://localhost")
    {
        var cliente = fabrica.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(direccion) });
        cliente.DefaultRequestHeaders.Add(EncabezadoAntiCsrfMiddleware.Encabezado, "1");
        return cliente;
    }

    public static async Task<PersonaDePrueba> CrearEmpresaConDireccion(WebApplicationFactory<Program> fabrica)
    {
        await using var alcance = fabrica.Services.CreateAsyncScope();
        var manejador = alcance.ServiceProvider
            .GetRequiredService<IManejador<CrearEmpresaInicial, EmpresaInicialCreada>>();
        var creada = (await manejador.ManejarAsync(
            new CrearEmpresaInicial(
                "API" + Guid.NewGuid().ToString("N")[..9].ToUpperInvariant(),
                "EMPRESA API",
                "601",
                "64000",
                $"direccion-{Guid.NewGuid():N}@prueba.mx",
                "Ana Dirección"),
            CancellationToken.None)).Valor;
        return new PersonaDePrueba(creada.EmpresaId, creada.UsuarioId, creada.Correo, creada.ContrasenaTemporal);
    }

    public static Task<HttpResponseMessage> IniciarSesion(HttpClient cliente, string correo, string contrasena) =>
        cliente.PostAsJsonAsync(Sesion, new IniciarSesion(correo, contrasena), Json);

    public static Task<HttpResponseMessage> CambiarContrasena(HttpClient cliente, string actual, string nueva) =>
        cliente.PutAsJsonAsync(Contrasena, new CambiarContrasena(actual, nueva), Json);

    /// <summary>Empresa nueva con una persona de Dirección que ya entró y cambió su contraseña temporal.</summary>
    public static async Task<(HttpClient Cliente, PersonaDePrueba Persona)> ConSesion(
        WebApplicationFactory<Program> fabrica)
    {
        var persona = await CrearEmpresaConDireccion(fabrica);
        var cliente = Cliente(fabrica);
        Exigir(await IniciarSesion(cliente, persona.Correo, persona.ContrasenaTemporal), HttpStatusCode.NoContent);
        Exigir(await CambiarContrasena(cliente, persona.ContrasenaTemporal, ContrasenaDefinitiva), HttpStatusCode.NoContent);
        return (cliente, persona);
    }

    /// <summary>Contexto de EF con el rol de la app y la empresa indicada, para preparar datos.</summary>
    public static NucleoDbContext Contexto(Guid empresaId)
    {
        var empresa = new EmpresaActual();
        empresa.Establecer(empresaId);
        var builder = new DbContextOptionsBuilder<NucleoDbContext>();
        builder.UsarZurqen(ZurqenApiFactory.ConnectionString, empresa, NucleoDbContext.Esquema, new UsuarioActual());
        return new NucleoDbContext(builder.Options);
    }

    private static void Exigir(HttpResponseMessage respuesta, HttpStatusCode esperado)
    {
        if (respuesta.StatusCode != esperado)
        {
            throw new InvalidOperationException(
                $"Se esperaba {esperado} y llegó {respuesta.StatusCode}: {respuesta.Content.ReadAsStringAsync().Result}");
        }
    }
}
