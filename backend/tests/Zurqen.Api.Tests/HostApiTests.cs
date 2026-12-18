using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zurqen.Api.Multiempresa;
using Zurqen.Compartido.Composicion;
using Zurqen.Nucleo.Infraestructura.Autenticacion;
using Zurqen.Nucleo.Infraestructura.Instalacion;

namespace Zurqen.Api.Tests;

/// <summary>
/// La API con un entorno y una cadena de conexión a elegir, para probar lo que cambia entre ellos. Fuera de
/// desarrollo guarda las llaves y los archivos en carpetas temporales, salvo que se pida probar sin ellas, y es una instalación
/// dedicada como la de zurqen_test, salvo que se pida otro modo (null: sin modo).
/// </summary>
public sealed class FabricaDeApi(
    string entorno,
    string? cadena = null,
    bool conCarpetaDeLlaves = true,
    int intentosPorMinuto = 10000,
    string? modoDeInstalacion = "Dedicada",
    bool conCandadoDeInstalacion = true,
    bool conCarpetaDeArchivos = true,
    bool conLlaveMaestra = true)
    : WebApplicationFactory<Program>
{
    private readonly DirectoryInfo _llaves = Directory.CreateTempSubdirectory("zurqen-llaves-");
    private readonly DirectoryInfo _archivos = Directory.CreateTempSubdirectory("zurqen-archivos-");
    private readonly DirectoryInfo _maestra = LlaveMaestraDePrueba.EnCarpeta();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(entorno);
        builder.UseSetting("ConnectionStrings:Zurqen", cadena ?? ZurqenApiFactory.ConnectionString);
        builder.UseSetting(RegistroDeAutenticacion.ClaveDeLimitePorMinuto, intentosPorMinuto.ToString());
        if (conCarpetaDeLlaves)
        {
            builder.UseSetting(SeguridadDelHost.ClaveCarpetaDeLlaves, _llaves.FullName);
        }

        if (conCarpetaDeArchivos)
        {
            builder.UseSetting(SeguridadDelHost.ClaveCarpetaDeArchivos, _archivos.FullName);
        }

        if (conLlaveMaestra)
        {
            builder.UseSetting(LlaveMaestraDelHost.ClaveDeCarpeta, _maestra.FullName);
        }

        if (modoDeInstalacion is not null)
        {
            builder.UseSetting(SeguridadDelHost.ClaveModoDeInstalacion, modoDeInstalacion);
        }

        if (!conCandadoDeInstalacion)
        {
            builder.ConfigureTestServices(s =>
                s.Remove(s.Single(d => d.ImplementationType == typeof(CandadoDeInstalacion))));
        }
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        _llaves.Delete(recursive: true);
        _archivos.Delete(recursive: true);
        _maestra.Delete(recursive: true);
    }
}

/// <summary>Composición del host: entornos, CORS, OpenAPI, salud y errores genéricos.</summary>
public sealed class HostApiTests(ZurqenApiFactory desarrollo) : IClassFixture<ZurqenApiFactory>
{
    private const string Series = "/api/v1/nucleo/series";
    private const string SinBase = "Host=localhost;Port=1;Database=x;Username=x;Password=x;Timeout=1";

    [Fact]
    public async Task Sin_base_de_datos_la_API_no_arranca_porque_no_puede_revisar_el_modo_de_instalacion()
    {
        await using var sinBase = new FabricaDeApi("Development", SinBase);

        Assert.ThrowsAny<NpgsqlException>(() => sinBase.CreateClient());
    }

    [Fact]
    public async Task La_API_no_arranca_si_la_base_se_instalo_con_otro_modo_y_dice_por_que()
    {
        desarrollo.CreateClient(); // zurqen_test queda fijada como dedicada, si no lo estaba.
        await using var compartida = new FabricaDeApi("Development", modoDeInstalacion: "Compartida");

        var error = Assert.Throws<InvalidOperationException>(() => compartida.CreateClient());

        Assert.Equal(
            "La base de datos se instaló como Dedicada y Zurqen:Instalacion dice Compartida. Si el cambio es a "
            + "propósito, hazlo primero con el Worker (cambiar-modo-de-instalacion --modo Compartida); si no, corrige "
            + "Zurqen:Instalacion.",
            error.Message);
    }

    [Fact]
    public async Task Salud_reporta_la_version_de_la_API()
    {
        var salud = await desarrollo.CreateClient().GetFromJsonAsync<JsonElement>("/health");

        Assert.Equal("0.1.0", salud.GetProperty("version").GetString());
    }

    /// <summary>Si la base se cae después de arrancar; sin base al arrancar, la API no arranca (RNF-SEG-06).</summary>
    [Fact]
    public async Task Sin_base_de_datos_la_salud_es_503_degradado()
    {
        await using var sinBase = new FabricaDeApi(
            "Development", SinBase, conCandadoDeInstalacion: false);

        var res = await sinBase.CreateClient().GetAsync("/health");
        var salud = await res.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, res.StatusCode);
        Assert.Equal("degradado", salud.GetProperty("estado").GetString());
        Assert.Equal("sin conexión", salud.GetProperty("baseDeDatos").GetString());
    }

    [Theory]
    [InlineData("Host=localhost;Database=zurqen_test;Username=zurqen_owner;Password=x", "zurqen_owner")]
    [InlineData("Host=localhost;Database=zurqen_test;Username=postgres;Password=x", "postgres")]
    public async Task Fuera_de_desarrollo_la_API_no_arranca_con_un_rol_que_se_salta_el_RLS(string cadena, string rol)
    {
        await using var produccion = new FabricaDeApi("Production", cadena);

        var error = Assert.Throws<InvalidOperationException>(() => produccion.CreateClient());

        Assert.StartsWith($"La cadena de conexión ConnectionStrings:Zurqen usa el rol {rol};", error.Message);
    }

    [Fact]
    public async Task Fuera_de_desarrollo_la_API_no_arranca_sin_carpeta_de_llaves()
    {
        await using var produccion = new FabricaDeApi("Production", conCarpetaDeLlaves: false);

        var error = Assert.Throws<InvalidOperationException>(() => produccion.CreateClient());

        Assert.StartsWith("Falta Zurqen:Llaves:Carpeta:", error.Message);
    }

    [Fact]
    public async Task Fuera_de_desarrollo_la_API_no_arranca_sin_carpeta_de_archivos()
    {
        await using var produccion = new FabricaDeApi("Production", conCarpetaDeArchivos: false);

        var error = Assert.Throws<InvalidOperationException>(() => produccion.CreateClient());

        Assert.StartsWith("Falta Zurqen:Archivos:Carpeta:", error.Message);
    }

    [Fact]
    public async Task Fuera_de_desarrollo_la_API_no_arranca_sin_llave_maestra()
    {
        await using var produccion = new FabricaDeApi("Production", conLlaveMaestra: false);

        var error = Assert.Throws<InvalidOperationException>(() => produccion.CreateClient());

        Assert.StartsWith("Falta Zurqen:LlaveMaestra:Carpeta:", error.Message);
    }

    [Fact]
    public async Task Fuera_de_desarrollo_la_API_no_arranca_sin_modo_de_instalacion()
    {
        await using var produccion = new FabricaDeApi("Production", modoDeInstalacion: null);

        var error = Assert.Throws<InvalidOperationException>(() => produccion.CreateClient());

        Assert.StartsWith("Falta Zurqen:Instalacion:", error.Message);
    }

    [Fact]
    public async Task En_desarrollo_arranca_sin_carpeta_de_llaves()
    {
        await using var sinLlaves = new FabricaDeApi("Development", conCarpetaDeLlaves: false);

        var res = await sinLlaves.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task El_encabezado_X_Empresa_Id_no_reemplaza_a_la_sesion()
    {
        await using var produccion = new FabricaDeApi("Production");
        var cliente = produccion.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        cliente.DefaultRequestHeaders.Add(EmpresaActualMiddleware.EncabezadoDesarrollo, Guid.CreateVersion7().ToString());

        var res = await cliente.GetAsync(Series);

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        var problema = await res.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("Sesión requerida", problema!.Title);
        Assert.Equal("Inicia sesión para continuar.", problema.Detail);
    }

    [Theory]
    [InlineData("no-es-uuid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task Una_empresa_que_no_es_UUID_valido_responde_400(string empresa)
    {
        var cliente = desarrollo.CreateClient();
        cliente.DefaultRequestHeaders.Add(EmpresaActualMiddleware.EncabezadoDesarrollo, empresa);

        var res = await cliente.GetAsync(Series);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var problema = await res.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("Empresa inválida", problema!.Title);
        Assert.Equal("El identificador de empresa no es un UUID válido.", problema.Detail);
    }

    [Fact]
    public async Task El_documento_OpenAPI_solo_se_publica_en_desarrollo()
    {
        await using var produccion = new FabricaDeApi("Production");

        var enDesarrollo = await desarrollo.CreateClient().GetAsync("/openapi/v1.json");
        var enProduccion = await produccion.CreateClient().GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, enDesarrollo.StatusCode);
        Assert.Contains("\"/api/v1/nucleo/series\"", await enDesarrollo.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, enProduccion.StatusCode);
    }

    /// <summary>
    /// RNF-MAN-03 (S2, D9): el frontend genera el tipo <c>Permiso</c> con los permisos que publican los manifiestos.
    /// </summary>
    [Fact]
    public async Task El_OpenAPI_describe_los_permisos_de_los_manifiestos_como_texto()
    {
        using var documento = JsonDocument.Parse(await desarrollo.CreateClient().GetStringAsync("/openapi/v1.json"));
        var esquemas = documento.RootElement.GetProperty("components").GetProperty("schemas");
        var declarados = desarrollo.Services.GetRequiredService<ModulosCompuestos>().Manifiestos
            .SelectMany(m => m.Permisos)
            .Select(d => d.Permiso.Nombre);

        var permiso = esquemas.GetProperty("Permiso");
        Assert.Equal("string", permiso.GetProperty("type").GetString());
        Assert.Equal(declarados, permiso.GetProperty("enum").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(
            "#/components/schemas/Permiso",
            esquemas.GetProperty("SesionDto").GetProperty("properties").GetProperty("permisos")
                .GetProperty("items").GetProperty("$ref").GetString());
    }

    [Theory]
    [InlineData("http://localhost:5173", true)]
    [InlineData("tauri://localhost", true)]
    [InlineData("https://sitio-ajeno.example", false)]
    public async Task CORS_solo_admite_los_origenes_configurados(string origen, bool admitido)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Get, "/health");
        peticion.Headers.Add("Origin", origen);

        var res = await desarrollo.CreateClient().SendAsync(peticion);

        Assert.Equal(admitido, res.Headers.TryGetValues("Access-Control-Allow-Origin", out var valores));
        if (admitido)
        {
            Assert.Equal([origen], valores!);
        }
    }

    [Fact]
    public async Task Una_ruta_inexistente_responde_404_con_problem_details()
    {
        var res = await desarrollo.CreateClient().GetAsync("/no-existe");

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
    }
}
