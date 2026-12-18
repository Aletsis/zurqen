using System.Net.Http.Json;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json.Serialization;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Api.Seguridad;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.SegundoFactor;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Aplicacion.Sucursales;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Endpoints;
using Zurqen.Nucleo.Infraestructura.Autenticacion;
using Zurqen.Nucleo.Infraestructura.Datos;
using Zurqen.Nucleo.Tests.Soporte;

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
        builder.UseSetting(SeguridadDelHost.ClaveCarpetaDeArchivos, Archivos.FullName);
        builder.UseSetting(LlaveMaestraDelHost.ClaveDeValor, LlaveMaestraDePrueba.Nueva());
    }

    /// <summary>Carpeta temporal de los archivos de las empresas.</summary>
    public DirectoryInfo Archivos { get; } = Directory.CreateTempSubdirectory("zurqen-archivos-");

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        Archivos.Delete(recursive: true);
        GC.SuppressFinalize(this);
    }
}

/// <summary>Llaves maestras desechables (S2, D5).</summary>
internal static class LlaveMaestraDePrueba
{
    public static string Nueva() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    /// <summary>Una carpeta temporal con la versión 1, como en el servidor: solo la lee su dueño.</summary>
    public static DirectoryInfo EnCarpeta()
    {
        var carpeta = Directory.CreateTempSubdirectory("zurqen-maestra-");
        var archivo = Path.Combine(carpeta.FullName, "1.llave");
        File.WriteAllText(archivo, Nueva());
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(archivo, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        return carpeta;
    }
}

/// <summary>Una persona de Dirección recién dada de alta con su empresa, como lo hace el Worker.</summary>
public sealed record PersonaDePrueba(Guid EmpresaId, Guid UsuarioId, string Correo, string ContrasenaTemporal)
{
    /// <summary>La app de autenticación de la persona, si ya activó el segundo factor.</summary>
    public SegundoFactorDePrueba? SegundoFactor { get; init; }
}

/// <summary>Hace de app de autenticación del teléfono, con el reloj de la API.</summary>
public sealed class SegundoFactorDePrueba(byte[] clave, TimeProvider reloj)
{
    private long ultimo = long.MinValue;

    public IReadOnlyList<string> CodigosDeRecuperacion { get; set; } = [];

    public long PasoActual => reloj.GetUtcNow().ToUnixTimeSeconds() / AutenticadorTotp.SegundosPorPaso;

    public static SegundoFactorDePrueba DesdeUri(string uri, TimeProvider reloj)
    {
        var secreto = System.Web.HttpUtility.ParseQueryString(new Uri(uri).Query)["secret"]!;
        return new SegundoFactorDePrueba(Base32Prueba.Decodificar(secreto), reloj);
    }

    public string CodigoDe(long paso) => AutenticadorTotp.Calcular(clave, paso);

    /// <summary>Un código que la API no ha visto: el del paso actual o, si ya se usó, el siguiente.</summary>
    public string NuevoCodigo()
    {
        var paso = Math.Max(PasoActual, ultimo + 1);
        if (paso > PasoActual + AutenticadorTotp.Tolerancia)
        {
            throw new InvalidOperationException(
                "La prueba usó más códigos de los que caben en 30 segundos: usa FabricaConReloj y avanza el reloj.");
        }

        ultimo = paso;
        return CodigoDe(paso);
    }
}

internal static class Sesiones
{
    public const string Sesion = "/api/v1/nucleo/sesion";
    public const string Contrasena = "/api/v1/nucleo/sesion/contrasena";
    public const string Activacion = "/api/v1/nucleo/sesion/segundo-factor/activacion";
    public const string Confirmacion = "/api/v1/nucleo/sesion/segundo-factor/activacion/confirmar";
    public const string Verificacion = "/api/v1/nucleo/sesion/segundo-factor/verificacion";
    public const string Recuperacion = "/api/v1/nucleo/sesion/segundo-factor/recuperacion";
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
                RfcDePrueba.Moral(),
                "EMPRESA API",
                "601",
                "64000",
                $"direccion-{Guid.NewGuid():N}@prueba.mx",
                "Ana",
                "Dirección",
                null),
            CancellationToken.None)).Valor;
        return new PersonaDePrueba(creada.EmpresaId, creada.UsuarioId, creada.Correo, creada.ContrasenaTemporal);
    }

    public static Task<HttpResponseMessage> IniciarSesion(HttpClient cliente, string correo, string contrasena) =>
        cliente.PostAsJsonAsync(Sesion, new IniciarSesion(correo, contrasena), Json);

    public static Task<HttpResponseMessage> CambiarContrasena(HttpClient cliente, string actual, string nueva) =>
        cliente.PutAsJsonAsync(Contrasena, new CambiarContrasena(actual, nueva), Json);

    public static Task<HttpResponseMessage> Verificar(HttpClient cliente, string codigo) =>
        cliente.PostAsJsonAsync(Verificacion, new VerificarSegundoFactor(codigo), Json);

    public static Task<HttpResponseMessage> Recuperar(HttpClient cliente, string codigo) =>
        cliente.PostAsJsonAsync(Recuperacion, new UsarCodigoDeRecuperacion(codigo), Json);

    public static async Task<InicioDeSesionDto> LeerInicio(HttpResponseMessage respuesta)
    {
        Exigir(respuesta, HttpStatusCode.OK);
        return (await respuesta.Content.ReadFromJsonAsync<InicioDeSesionDto>(Json))!;
    }

    /// <summary>Activa el segundo factor con la sesión del cliente, como lo haría la persona con su teléfono.</summary>
    public static async Task<SegundoFactorDePrueba> ActivarSegundoFactor(
        WebApplicationFactory<Program> fabrica, HttpClient cliente)
    {
        var inicio = await cliente.PostAsync(Activacion, null);
        Exigir(inicio, HttpStatusCode.OK);
        var activacion = (await inicio.Content.ReadFromJsonAsync<ActivacionIniciada>(Json))!;
        var app = SegundoFactorDePrueba.DesdeUri(activacion.Uri, fabrica.Services.GetRequiredService<TimeProvider>());

        var confirmacion = await cliente.PostAsJsonAsync(Confirmacion, new ConfirmarActivacion(app.NuevoCodigo()), Json);
        Exigir(confirmacion, HttpStatusCode.OK);
        app.CodigosDeRecuperacion =
            (await confirmacion.Content.ReadFromJsonAsync<ActivacionConfirmada>(Json))!.CodigosDeRecuperacion;
        return app;
    }

    /// <summary>Contraseña y código de la app en un cliente nuevo.</summary>
    public static async Task<HttpClient> EntrarConSegundoFactor(
        WebApplicationFactory<Program> fabrica, PersonaDePrueba persona, string contrasena = ContrasenaDefinitiva)
    {
        var cliente = Cliente(fabrica);
        if (!(await LeerInicio(await IniciarSesion(cliente, persona.Correo, contrasena))).RequiereSegundoFactor)
        {
            throw new InvalidOperationException("Se esperaba que el inicio de sesión pidiera el segundo factor.");
        }

        Exigir(await Verificar(cliente, persona.SegundoFactor!.NuevoCodigo()), HttpStatusCode.NoContent);
        return cliente;
    }

    /// <summary>
    /// Empresa nueva con una persona de Dirección que ya entró, cambió su contraseña temporal y activó el segundo
    /// factor (RF-NUC-02: Dirección no puede usar ZURQEN sin él).
    /// </summary>
    public static async Task<(HttpClient Cliente, PersonaDePrueba Persona)> ConSesion(
        WebApplicationFactory<Program> fabrica)
    {
        var persona = await CrearEmpresaConDireccion(fabrica);
        var cliente = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(cliente, persona.Correo, persona.ContrasenaTemporal));
        Exigir(await CambiarContrasena(cliente, persona.ContrasenaTemporal, ContrasenaDefinitiva), HttpStatusCode.NoContent);
        var app = await ActivarSegundoFactor(fabrica, cliente);
        return (cliente, persona with { SegundoFactor = app });
    }

    /// <summary>
    /// Persona con membresía en la empresa y contraseña definitiva; regresa su correo. Si alguna de sus funciones exige
    /// segundo factor, tendrá que activarlo al entrar.
    /// </summary>
    public static async Task<string> AgregarPersona(Guid empresaId, string contrasena, params Plantilla[] funciones)
    {
        var usuario = Usuario.Crear($"persona-{Guid.NewGuid():N}@prueba.mx", "Beto", "Pruebas", null).Valor;
        usuario.CambiarContrasena(new ContrasenasDeIdentity(new PasswordHasher<UsuarioDeIdentidad>())
            .Cifrar(usuario, contrasena));
        await using var db = Contexto(empresaId);
        db.Usuarios.Add(usuario);
        var ids = await db.Funciones.Where(f => funciones.Contains(f.Plantilla!.Value)).Select(f => f.Id).ToListAsync();
        db.Membresias.Add(Membresia.Crear(usuario.Id, ids).Valor);
        await db.SaveChangesAsync();
        return usuario.Correo.Valor;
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

    /// <summary>El id de la sucursal con la que nació la empresa de la sesión.</summary>
    public static async Task<Guid> MatrizDe(HttpClient cliente) =>
        (await cliente.GetFromJsonAsync<Pagina<SucursalDto>>("/api/v1/nucleo/sucursales", Json))!
            .Elementos.Single(s => s.Clave == "MATRIZ").Id;

    public static void Exigir(HttpResponseMessage respuesta, HttpStatusCode esperado)
    {
        if (respuesta.StatusCode != esperado)
        {
            throw new InvalidOperationException(
                $"Se esperaba {esperado} y llegó {respuesta.StatusCode}: {respuesta.Content.ReadAsStringAsync().Result}");
        }
    }
}
