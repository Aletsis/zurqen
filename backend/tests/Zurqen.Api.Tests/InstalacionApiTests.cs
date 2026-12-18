using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Zurqen.Api.Tests;

/// <summary>RNF-SEG-06: lo público de la instalación, que sale de la configuración y nunca de la petición.</summary>
public sealed class InstalacionApiTests(ZurqenApiFactory desarrollo) : IClassFixture<ZurqenApiFactory>
{
    private const string Instalacion = "/api/v1/nucleo/instalacion";

    [Fact]
    public async Task Sin_sesion_dice_que_una_instalacion_dedicada_acepta_nombre_de_usuario()
    {
        var res = await desarrollo.CreateClient().GetAsync(Instalacion);

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("""{"aceptaNombreDeUsuario":true}""", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Una_instalacion_compartida_no_acepta_nombre_de_usuario()
    {
        // Sin el candado: zurqen_test es dedicada y una API compartida no arrancaría con ella.
        await using var compartida = new FabricaDeApi(
            "Development", modoDeInstalacion: "Compartida", conCandadoDeInstalacion: false);

        var instalacion = await compartida.CreateClient().GetFromJsonAsync<JsonElement>(Instalacion);

        Assert.False(instalacion.GetProperty("aceptaNombreDeUsuario").GetBoolean());
    }

    [Fact]
    public async Task La_peticion_no_cambia_el_modo()
    {
        var cliente = desarrollo.CreateClient();
        cliente.DefaultRequestHeaders.Add("Zurqen-Instalacion", "Compartida");

        var instalacion = await cliente.GetFromJsonAsync<JsonElement>(
            $"{Instalacion}?Zurqen:Instalacion=Compartida&modo=Compartida");

        Assert.True(instalacion.GetProperty("aceptaNombreDeUsuario").GetBoolean());
    }

    [Fact]
    public async Task El_contrato_OpenAPI_explica_el_endpoint_a_quien_lo_consume()
    {
        var documento = await desarrollo.CreateClient().GetFromJsonAsync<JsonElement>("/openapi/v1.json");

        var operacion = documento.GetProperty("paths").GetProperty(Instalacion).GetProperty("get");
        Assert.Equal("ObtenerInstalacion", operacion.GetProperty("operationId").GetString());
        Assert.Equal("Instalación", operacion.GetProperty("tags")[0].GetString());
        Assert.Equal(
            "Dice si en esta instalación se puede entrar con nombre de usuario.",
            operacion.GetProperty("summary").GetString());
        Assert.Equal(
            "Público: la pantalla de inicio lo lee antes de que alguien entre, para la etiqueta del campo. Solo en "
            + "una instalación dedicada se acepta nombre de usuario; en una compartida (SaaS) se entra con correo. "
            + "Lo decide la configuración del servidor (Zurqen:Instalacion), nunca la petición.",
            operacion.GetProperty("description").GetString());
    }
}
