using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Zurqen.Api.Multiempresa;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Series;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Series;
using Zurqen.Nucleo.Infraestructura.Datos;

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
    private const string Series = "/api/v1/nucleo/series";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static async Task<Guid> CrearEmpresa()
    {
        var empresa = new Empresa(
            "API" + Guid.NewGuid().ToString("N")[..9].ToUpperInvariant(), "EMPRESA API", "626", "64000");
        var actual = new EmpresaActual();
        actual.Establecer(empresa.Id);
        var builder = new DbContextOptionsBuilder<NucleoDbContext>();
        builder.UsarZurqen(ZurqenApiFactory.ConnectionString, actual, NucleoDbContext.Esquema);
        await using var db = new NucleoDbContext(builder.Options);
        db.Empresas.Add(empresa);
        await db.SaveChangesAsync();
        return empresa.Id;
    }

    private async Task<HttpClient> ClienteDeEmpresaNueva()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(EmpresaActualMiddleware.EncabezadoDesarrollo, (await CrearEmpresa()).ToString());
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
    public async Task Api_sin_empresa_activa_responde_400_con_problem_details()
    {
        var res = await factory.CreateClient().GetAsync(Series);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Empresa_invalida_responde_400()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(EmpresaActualMiddleware.EncabezadoDesarrollo, "no-es-uuid");

        var res = await client.GetAsync(Series);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Cada_empresa_lista_solo_sus_series()
    {
        var a = await ClienteDeEmpresaNueva();
        var b = await ClienteDeEmpresaNueva();

        var creada = await a.PostAsJsonAsync(Series, new CrearSerie(TipoDocumento.Factura, "a"), Json);
        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        await b.PostAsJsonAsync(Series, new CrearSerie(TipoDocumento.Factura, "B"), Json);

        var pagina = await a.GetFromJsonAsync<Pagina<SerieDto>>(Series, Json);

        var serie = Assert.Single(pagina!.Elementos);
        Assert.Equal("A", serie.Prefijo);
        Assert.Equal(1, serie.SiguienteFolio);
        Assert.Null(pagina.SiguienteCursor);
    }

    [Fact]
    public async Task Crear_regresa_la_ubicacion_de_la_serie_creada()
    {
        var a = await ClienteDeEmpresaNueva();

        var creada = await a.PostAsJsonAsync(Series, new CrearSerie(TipoDocumento.Pago, "P"), Json);
        var serie = await creada.Content.ReadFromJsonAsync<SerieDto>(Json);
        var leida = await a.GetFromJsonAsync<SerieDto>(creada.Headers.Location, Json);

        Assert.Equal($"{Series}/{serie!.Id}", creada.Headers.Location?.ToString());
        Assert.Equal(serie, leida);
    }

    [Fact]
    public async Task Serie_de_otra_empresa_responde_404()
    {
        var a = await ClienteDeEmpresaNueva();
        var b = await ClienteDeEmpresaNueva();
        var creada = await a.PostAsJsonAsync(Series, new CrearSerie(TipoDocumento.Factura, "A"), Json);

        var res = await b.GetAsync(creada.Headers.Location);

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task Serie_duplicada_responde_409_con_problem_details()
    {
        var a = await ClienteDeEmpresaNueva();
        var cmd = new CrearSerie(TipoDocumento.Cotizacion, "COT");

        await a.PostAsJsonAsync(Series, cmd, Json);
        var dup = await a.PostAsJsonAsync(Series, cmd, Json);

        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        var problema = await dup.Content.ReadFromJsonAsync<ProblemDetails>(Json);
        Assert.Equal("Ya existe la serie COT para Cotizacion.", problema!.Detail);
    }

    [Fact]
    public async Task Prefijo_vacio_responde_400_con_el_campo_en_error()
    {
        var a = await ClienteDeEmpresaNueva();

        var res = await a.PostAsJsonAsync(Series, new CrearSerie(TipoDocumento.Pago, "  "), Json);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var problema = await res.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Json);
        Assert.Contains("prefijo", problema!.Errors.Keys);
    }

    [Fact]
    public async Task Listar_pagina_con_cursor()
    {
        var a = await ClienteDeEmpresaNueva();
        foreach (var prefijo in new[] { "A", "B", "C" })
        {
            await a.PostAsJsonAsync(Series, new CrearSerie(TipoDocumento.Factura, prefijo), Json);
        }

        var primera = await a.GetFromJsonAsync<Pagina<SerieDto>>($"{Series}?limite=2", Json);
        var segunda = await a.GetFromJsonAsync<Pagina<SerieDto>>(
            $"{Series}?limite=2&cursor={primera!.SiguienteCursor}", Json);

        Assert.Equal(2, primera.Elementos.Count);
        Assert.Single(segunda!.Elementos);
        Assert.Null(segunda.SiguienteCursor);
    }

    [Fact]
    public async Task Tipo_de_documento_como_numero_se_rechaza()
    {
        var a = await ClienteDeEmpresaNueva();

        var res = await a.PostAsJsonAsync(Series, new { tipoDocumento = 1, prefijo = "A" });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}
