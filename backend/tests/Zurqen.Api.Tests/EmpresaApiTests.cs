using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Tests.Soporte;
using static Zurqen.Api.Tests.Sesiones;

namespace Zurqen.Api.Tests;

/// <summary>
/// La API con catálogos fijos: zurqen_test no tiene los del SAT y los de Fiscal se prueban aparte.
/// </summary>
public sealed class FabricaConCatalogos : ZurqenApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(s => s.AddScoped<ICatalogosSat, Catalogos>());
    }

    private sealed class Catalogos : ICatalogosSat
    {
        public Task<ClaveSat?> ObtenerVigenteAsync(
            CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct) =>
            Task.FromResult((catalogo, clave) is (CatalogoSat.RegimenFiscal, "601") or (CatalogoSat.CodigoPostal, "64000")
                ? new ClaveSat(clave, "De prueba", new DateOnly(2022, 1, 1), null,
                    new Dictionary<string, string> { ["moral"] = "true", ["fisica"] = "false" })
                : null);

        public async Task<IReadOnlyList<ClaveSat>> ListarVigentesAsync(
            CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct) =>
            await ObtenerVigenteAsync(catalogo, clave, fecha, ct) is { } vigente ? [vigente] : [];
    }
}

/// <summary>RF-NUC-06 y RF-NUC-10 de punta a punta: datos fiscales y logotipo de la empresa activa.</summary>
public sealed class EmpresaApiTests(FabricaConCatalogos fabrica) : IClassFixture<FabricaConCatalogos>
{
    private const string Ruta = "/api/v1/nucleo/empresa";
    private const string RutaDelLogotipo = "/api/v1/nucleo/empresa/logotipo";
    private const string Contrasena = "contraseña de prueba larga";

    private static async Task<T> Leer<T>(HttpResponseMessage respuesta, HttpStatusCode esperado = HttpStatusCode.OK)
    {
        Exigir(respuesta, esperado);
        return (await respuesta.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static Task<HttpResponseMessage> Cambiar(
        HttpClient cliente, string rfc, string regimen = "601", string cp = "64000") =>
        cliente.PutAsJsonAsync(Ruta, new CambiarDatosFiscales(
            rfc, "EMPRESA NUEVA", regimen, new DireccionCapturada("Av. Juárez", "12", null, "Centro", cp, "Monterrey")), Json);

    /// <summary>Con un nombre y un tipo que mienten: la API solo debe ver el contenido.</summary>
    private static Task<HttpResponseMessage> Subir(HttpClient cliente, byte[] contenido, string campo = "archivo")
    {
        var archivo = new ByteArrayContent(contenido);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/svg+xml");
        return cliente.PutAsync(RutaDelLogotipo, new MultipartFormDataContent { { archivo, campo, "../logo.svg" } });
    }

    private static async Task<RegistroDeBitacoraDto> UltimoRegistro(HttpClient cliente, string accion) =>
        (await Leer<Pagina<RegistroDeBitacoraDto>>(
            await cliente.GetAsync($"/api/v1/nucleo/bitacora?accion={accion}"))).Elementos[0];

    [Fact]
    public async Task Direccion_cambia_los_datos_fiscales_y_se_ven_en_la_sesion_y_la_bitacora()
    {
        var (direccion, _) = await ConSesion(fabrica);
        var antes = await Leer<EmpresaDto>(await direccion.GetAsync(Ruta));
        var rfc = RfcDePrueba.Moral();

        var cambiada = await Leer<EmpresaDto>(await Cambiar(direccion, rfc.ToLowerInvariant()));

        Assert.Equal(new EmpresaDto(
            rfc, "EMPRESA NUEVA", "601", "64000",
            new DireccionDto("Av. Juárez", "12", null, "Centro", "64000", "Monterrey", "De prueba"), false, EstimuloFronterizo.Ninguno, null), cambiada);
        Assert.Equal(cambiada, await Leer<EmpresaDto>(await direccion.GetAsync(Ruta)));
        Assert.Equal(rfc, (await Leer<SesionDto>(await direccion.GetAsync(Sesion))).Empresa.Rfc);
        var registro = await UltimoRegistro(direccion, "empresa.datos-fiscales-cambiados");
        Assert.Equal(antes.Rfc, registro.Antes!.Value.GetProperty("rfc").GetString());
        Assert.Equal(rfc, registro.Despues!.Value.GetProperty("rfc").GetString());
    }

    [Fact]
    public async Task Los_datos_invalidos_son_400_por_campo_y_el_RFC_de_otra_empresa_409()
    {
        var (direccion, _) = await ConSesion(fabrica);
        var ocupado = RfcDePrueba.Moral();
        Exigir(await Cambiar((await ConSesion(fabrica)).Cliente, ocupado), HttpStatusCode.OK);

        var malFormado = await Leer<ValidationProblemDetails>(
            await Cambiar(direccion, "ABC011301AB1"), HttpStatusCode.BadRequest);
        var sinVigencia = await Leer<ValidationProblemDetails>(
            await Cambiar(direccion, RfcDePrueba.Moral(), cp: "99999"), HttpStatusCode.BadRequest);
        var deFisica = await Leer<ValidationProblemDetails>(
            await Cambiar(direccion, RfcDePrueba.Fisica()), HttpStatusCode.BadRequest);
        var repetido = await Leer<ProblemDetails>(await Cambiar(direccion, ocupado), HttpStatusCode.Conflict);

        Assert.Equal(["rfc"], malFormado.Errors.Keys);
        Assert.Equal(["domicilio.codigoPostal"], sinVigencia.Errors.Keys);
        Assert.Equal(["regimenFiscal"], deFisica.Errors.Keys);
        Assert.Equal($"Ya hay otra empresa registrada con el RFC {ocupado}.", repetido.Detail);
    }

    [Fact]
    public async Task El_logotipo_se_sube_se_ve_y_se_reemplaza()
    {
        var (direccion, persona) = await ConSesion(fabrica);
        var sinLogotipo = await Leer<ProblemDetails>(await direccion.GetAsync(RutaDelLogotipo), HttpStatusCode.NotFound);

        var conPng = await Leer<EmpresaDto>(await Subir(direccion, Imagenes.Png));
        var png = await direccion.GetAsync(RutaDelLogotipo);
        var conJpeg = await Leer<EmpresaDto>(await Subir(direccion, Imagenes.Jpeg));
        var jpeg = await direccion.GetAsync(RutaDelLogotipo);

        Assert.Equal("La empresa todavía no tiene logotipo.", sinLogotipo.Detail);
        Assert.Equal("image/png", conPng.Logotipo!.TipoDeContenido);
        Exigir(png, HttpStatusCode.OK);
        Assert.Equal("image/png", png.Content.Headers.ContentType!.ToString());
        Assert.Equal(["nosniff"], png.Headers.GetValues("X-Content-Type-Options"));
        Assert.Equal("no-store, private", png.Headers.CacheControl!.ToString());
        Assert.Equal(Imagenes.Png, await png.Content.ReadAsByteArrayAsync());
        Assert.NotEqual(conPng.Logotipo.Version, conJpeg.Logotipo!.Version);
        Assert.Equal("image/jpeg", jpeg.Content.Headers.ContentType!.ToString());
        var carpeta = new DirectoryInfo(Path.Combine(fabrica.Archivos.FullName, persona.EmpresaId.ToString()));
        Assert.Equal($"{conJpeg.Logotipo.Version}.jpg", Assert.Single(carpeta.GetFiles("*", SearchOption.AllDirectories)).Name);
        var registro = await UltimoRegistro(direccion, "empresa.logotipo-cambiado");
        Assert.Equal("image/png", registro.Antes!.Value.GetProperty("tipoDeContenido").GetString());
    }

    [Fact]
    public async Task RNF_SEG_02_el_logotipo_de_una_empresa_no_se_ve_en_otra()
    {
        var (una, _) = await ConSesion(fabrica);
        var (otra, _) = await ConSesion(fabrica);
        Exigir(await Subir(una, Imagenes.Png), HttpStatusCode.OK);

        Assert.Equal(HttpStatusCode.NotFound, (await otra.GetAsync(RutaDelLogotipo)).StatusCode);
        Assert.Null((await Leer<EmpresaDto>(await otra.GetAsync(Ruta))).Logotipo);
    }

    [Fact]
    public async Task Un_archivo_que_no_sirve_es_400_en_el_campo_archivo()
    {
        var (direccion, _) = await ConSesion(fabrica);

        async Task<string> Error(byte[] contenido, string campo = "archivo") =>
            Assert.Single((await Leer<ValidationProblemDetails>(
                await Subir(direccion, contenido, campo), HttpStatusCode.BadRequest)).Errors["archivo"]);

        Assert.Equal("El logotipo debe ser una imagen PNG o JPEG.", await Error(Imagenes.Svg));
        Assert.Equal("El logotipo no puede pesar más de 1 MB.", await Error(Imagenes.PngDe(1_048_577)));
        Assert.Equal("Elige la imagen del logotipo.", await Error([]));
        Assert.Equal("Elige la imagen del logotipo.", await Error(Imagenes.Png, "otro"));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await direccion.PutAsJsonAsync(RutaDelLogotipo, "x")).StatusCode);
    }

    /// <summary>El servidor de pruebas no aplica el tope (lo hace Kestrel); se revisa que el endpoint lo declare.</summary>
    [Fact]
    public void La_peticion_del_logotipo_tiene_tope_de_2_MB()
    {
        var endpoint = fabrica.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Single(e => e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == "CambiarLogotipo");

        Assert.Equal(2 * 1024 * 1024, endpoint.Metadata.GetMetadata<IRequestSizeLimitMetadata>()!.MaxRequestBodySize);
    }

    [Fact]
    public async Task Ventas_no_ve_ni_cambia_los_datos_de_la_empresa()
    {
        var (_, persona) = await ConSesion(fabrica);
        var correo = await AgregarPersona(persona.EmpresaId, Contrasena, Plantilla.Ventas);
        var ventas = Cliente(fabrica);
        Exigir(await IniciarSesion(ventas, correo, Contrasena), HttpStatusCode.OK);

        Assert.Equal(HttpStatusCode.Forbidden, (await ventas.GetAsync(Ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Cambiar(ventas, RfcDePrueba.Moral())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ventas.GetAsync(RutaDelLogotipo)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Subir(ventas, Imagenes.Png)).StatusCode);
    }
}
