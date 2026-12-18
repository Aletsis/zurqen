using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Series;
using Zurqen.Nucleo.Contratos.Folios;

namespace Zurqen.Api.Tests;

public sealed class ApiTests(ZurqenApiFactory factory) : IClassFixture<ZurqenApiFactory>
{
    private const string Series = "/api/v1/nucleo/series";

    private static readonly JsonSerializerOptions Json = Sesiones.Json;

    private async Task<HttpClient> ClienteDeEmpresaNueva() => (await Sesiones.ConSesion(factory)).Cliente;

    [Fact]
    public async Task Health_responde_ok_con_base_de_datos()
    {
        var res = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/health");

        Assert.Equal("ok", res.GetProperty("estado").GetString());
        Assert.Equal("ok", res.GetProperty("baseDeDatos").GetString());
    }

    [Fact]
    public async Task Api_sin_sesion_responde_401_con_problem_details()
    {
        var res = await factory.CreateClient().GetAsync(Series);

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        var problema = await res.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("Inicia sesión para continuar.", problema!.Detail);
    }

    [Fact]
    public async Task Prefijo_vacio_responde_400_con_el_campo_en_error()
    {
        var a = await ClienteDeEmpresaNueva();

        var res = await a.PostAsJsonAsync(Series, new CrearSerie(await Sesiones.MatrizDe(a), TipoDocumento.Pago, "  "), Json);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var problema = await res.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Json);
        Assert.Contains("prefijo", problema!.Errors.Keys);
    }

    [Fact]
    public async Task Tipo_de_documento_como_numero_se_rechaza()
    {
        var a = await ClienteDeEmpresaNueva();

        var res = await a.PostAsJsonAsync(Series, new { sucursalId = await Sesiones.MatrizDe(a), tipoDocumento = 1, prefijo = "A" }, Json);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        await AssertProblemaEnEspanol(res, "Petición mal formada", ProblemasEnEspanol.PeticionMalFormada);
    }

    [Fact]
    public async Task Cuerpo_que_no_es_json_responde_400_en_espanol()
    {
        var a = await ClienteDeEmpresaNueva();

        var res = await a.PostAsync(Series, new StringContent("{ prefijo:", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        await AssertProblemaEnEspanol(res, "Petición mal formada", ProblemasEnEspanol.PeticionMalFormada);
    }

    [Fact]
    public async Task Ruta_que_no_existe_responde_404_en_espanol()
    {
        var a = await ClienteDeEmpresaNueva();

        var res = await a.GetAsync("/api/v1/nucleo/no-existe");

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        await AssertProblemaEnEspanol(res, "No encontrado", ProblemasEnEspanol.RutaInexistente);
    }

    [Fact]
    public async Task Metodo_que_la_ruta_no_acepta_responde_405_en_espanol()
    {
        var a = await ClienteDeEmpresaNueva();

        var res = await a.DeleteAsync(Series);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, res.StatusCode);
        await AssertProblemaEnEspanol(res, "Método no permitido", ProblemasEnEspanol.MetodoNoPermitido);
    }

    [Fact]
    public async Task Los_problemas_propios_conservan_su_titulo_y_su_detalle()
    {
        var a = await ClienteDeEmpresaNueva();

        var noEncontrada = await a.GetAsync($"{Series}/{Guid.CreateVersion7()}");
        var invalida = await a.PostAsJsonAsync(Series, new CrearSerie(await Sesiones.MatrizDe(a), TipoDocumento.Factura, ""), Json);

        var problema = await noEncontrada.Content.ReadFromJsonAsync<ProblemDetails>(Json);
        Assert.Equal("No encontrado", problema!.Title);
        Assert.NotEqual(ProblemasEnEspanol.RutaInexistente, problema.Detail);
        var validacion = await invalida.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Json);
        Assert.NotEqual("Petición mal formada", validacion!.Title);
        Assert.Null(validacion.Detail);
    }

    private static async Task AssertProblemaEnEspanol(HttpResponseMessage res, string titulo, string detalle)
    {
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        var problema = await res.Content.ReadFromJsonAsync<ProblemDetails>(Json);
        Assert.Equal(titulo, problema!.Title);
        Assert.Equal(detalle, problema.Detail);
        Assert.Equal((int)res.StatusCode, problema.Status);
    }
}
