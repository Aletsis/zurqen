using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Zurqen.Api.Multiempresa;
using Zurqen.Api.Series;
using Zurqen.Nucleo.Datos;
using Zurqen.Nucleo.Empresas;
using Zurqen.Nucleo.Multiempresa;
using Zurqen.Nucleo.Series;

namespace Zurqen.Api.Tests;

public sealed class ZurqenApiFactory : WebApplicationFactory<Program>
{
    public static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("ZURQEN_TEST_CS")
        ?? "Host=localhost;Database=zurqen_test;Username=zurqen_app;Password=zurqen_app_dev";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Zurqen", ConnectionString);
    }
}

public sealed class ApiTests(ZurqenApiFactory factory) : IClassFixture<ZurqenApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static async Task<Guid> CrearEmpresa()
    {
        var empresa = new Empresa
        {
            Rfc = "API" + Guid.NewGuid().ToString("N")[..9].ToUpperInvariant(),
            RazonSocial = "EMPRESA API",
            RegimenFiscal = "601",
            CodigoPostal = "64000",
        };
        var actual = new EmpresaActual();
        actual.Establecer(empresa.Id);
        var builder = new DbContextOptionsBuilder<ZurqenDbContext>();
        builder.UsarZurqen(ZurqenApiFactory.ConnectionString, actual);
        await using var db = new ZurqenDbContext(builder.Options, actual);
        db.Empresas.Add(empresa);
        await db.SaveChangesAsync();
        return empresa.Id;
    }

    private HttpClient ClienteDe(Guid empresaId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(EmpresaActualMiddleware.EncabezadoDesarrollo, empresaId.ToString());
        return client;
    }

    [Fact]
    public async Task Health_responde_ok_con_base_de_datos()
    {
        var res = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/health");

        Assert.Equal("ok", res.GetProperty("estado").GetString());
        Assert.Equal("ok", res.GetProperty("baseDeDatos").GetString());
    }

    [Fact]
    public async Task Api_sin_empresa_activa_responde_400()
    {
        var res = await factory.CreateClient().GetAsync("/api/v1/series");

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Empresa_invalida_responde_400()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(EmpresaActualMiddleware.EncabezadoDesarrollo, "no-es-uuid");

        var res = await client.GetAsync("/api/v1/series");

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Cada_empresa_lista_solo_sus_series()
    {
        var a = ClienteDe(await CrearEmpresa());
        var b = ClienteDe(await CrearEmpresa());

        var creada = await a.PostAsJsonAsync("/api/v1/series", new CrearSerie(TipoDocumento.Factura, "a"), Json);
        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        await b.PostAsJsonAsync("/api/v1/series", new CrearSerie(TipoDocumento.Factura, "B"), Json);

        var seriesA = await a.GetFromJsonAsync<List<SerieDto>>("/api/v1/series", Json);

        var serie = Assert.Single(seriesA!);
        Assert.Equal("A", serie.Prefijo);
        Assert.Equal(1, serie.SiguienteFolio);
    }

    [Fact]
    public async Task Serie_duplicada_responde_409()
    {
        var a = ClienteDe(await CrearEmpresa());
        var cmd = new CrearSerie(TipoDocumento.Cotizacion, "COT");

        await a.PostAsJsonAsync("/api/v1/series", cmd, Json);
        var dup = await a.PostAsJsonAsync("/api/v1/series", cmd, Json);

        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
    }

    [Fact]
    public async Task Prefijo_vacio_responde_400()
    {
        var a = ClienteDe(await CrearEmpresa());

        var res = await a.PostAsJsonAsync("/api/v1/series", new CrearSerie(TipoDocumento.Pago, "  "), Json);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}
