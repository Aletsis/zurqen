using System.Text.Json.Serialization;
using Zurqen.Api.Multiempresa;
using Zurqen.Api.Series;
using Zurqen.Nucleo.Datos;
using Zurqen.Nucleo.Multiempresa;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Zurqen")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:Zurqen.");

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddScoped<EmpresaActual>();
builder.Services.AddScoped<IEmpresaActual>(sp => sp.GetRequiredService<EmpresaActual>());
builder.Services.AddDbContext<ZurqenDbContext>((sp, options) =>
    options.UsarZurqen(connectionString, sp.GetRequiredService<IEmpresaActual>()));

var origenes = builder.Configuration.GetSection("Cors:Origenes").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(origenes)
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHttpsRedirection();
}

app.UseCors();
app.UseMiddleware<EmpresaActualMiddleware>();

var version = typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

app.MapGet("/health", async (ZurqenDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct)
        ? Results.Ok(new { estado = "ok", version, baseDeDatos = "ok" })
        : Results.Json(new { estado = "degradado", version, baseDeDatos = "sin conexión" }, statusCode: 503))
    .WithName("Salud");

var v1 = app.MapGroup("/api/v1").RequerirEmpresa();
v1.MapSeries();

app.Run();

/// <summary>Visible para las pruebas de integración (WebApplicationFactory).</summary>
public partial class Program;
