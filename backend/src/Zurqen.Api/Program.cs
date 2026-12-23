using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Zurqen.Api.Multiempresa;
using Zurqen.Api.Seguridad;
using Zurqen.Comercial;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Facturacion;
using Zurqen.Fiscal;
using Zurqen.Nucleo;
using Zurqen.Nucleo.Infraestructura.Datos;

var builder = WebApplication.CreateBuilder(args);

// Fuera de desarrollo no arranca con un rol que se salta el RLS, sin carpeta para las llaves (D9), sin carpeta para los
// archivos (S2, D6), sin llave maestra (S2, D5) ni sin modo de instalación (RNF-SEG-06). El build arranca la API como Production solo para escribir el OpenAPI
// (GetDocument.Insider): ahí no se cifra nada ni se atienden peticiones.
builder.ExigirRolDeAplicacion();
var escribiendoOpenApi = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";
if (!escribiendoOpenApi)
{
    builder.AgregarLlavesDeProteccion();
    builder.AgregarAlmacenDeArchivos();
    builder.AgregarLlaveMaestra();
    builder.ExigirModoDeInstalacion();
}

// La IP del cliente (bitácora y límite de peticiones) solo se toma de X-Forwarded-For si viene de un proxy de confianza.
builder.AgregarProxiesDeConfianza();

// El host solo compone módulos; cada uno registra sus servicios y publica sus rutas.
IModulo[] modulos = [new ModuloNucleo(), new ModuloFiscal(), new ModuloComercial(), new ModuloFacturacion()];
builder.Services.AgregarModulos(builder.Configuration, modulos);

// El build solo describe los endpoints: no corre las tareas de arranque (como el candado del modo de instalación),
// que tocarían la base.
if (escribiendoOpenApi)
{
    builder.Services.RemoveAll<IHostedService>();
}

// Evaluador de políticas por endpoint; las políticas las declara cada módulo.
builder.Services.AddAuthorization();
builder.Services.AddOpenApi(o => o.AgregarEsquemasDeZurqen());
builder.Services.AgregarProblemasEnEspanol();
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

var origenes = builder.Configuration.GetSection("Cors:Origenes").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(origenes)
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}
else
{
    app.UseHttpsRedirection();
}

// Las peticiones mal formadas (JSON inválido, parámetros) conservan su 400; lo demás es 500. Los 400 no se registran
// como fallas: son errores de quien llama.
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = e => e is BadHttpRequestException malFormada
        ? malFormada.StatusCode
        : StatusCodes.Status500InternalServerError,
    SuppressDiagnosticsCallback = c => c.Exception is BadHttpRequestException,
});
app.UseStatusCodePages();
app.UseCors();
app.UseMiddleware<EncabezadoAntiCsrfMiddleware>();
app.UseAuthentication();
app.UseMiddleware<EmpresaActualMiddleware>();
app.UseAuthorization();
app.UseRateLimiter();

var version = typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

app.MapGet("/health", async (NucleoDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct)
        ? Results.Ok(new EstadoDeSalud("ok", version, "ok"))
        : Results.Json(new EstadoDeSalud("degradado", version, "sin conexión"), statusCode: 503))
    .AllowAnonymous()
    .WithName("Salud")
    .Produces<EstadoDeSalud>()
    .Produces<EstadoDeSalud>(StatusCodes.Status503ServiceUnavailable);

// Todo exige sesión salvo lo marcado con AllowAnonymous (política de respaldo del Núcleo, S1 D5), y lo de un módulo
// que no es base, que esté activo en la empresa (RF-NUC-13).
app.MapGroup("/api/v1").MapearModulos(modulos);

app.Run();

/// <summary>Estado de la API y de su conexión a la base de datos.</summary>
public sealed record EstadoDeSalud(string Estado, string Version, string BaseDeDatos);

/// <summary>Visible para las pruebas de integración (WebApplicationFactory).</summary>
public partial class Program;
