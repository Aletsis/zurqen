using System.Net.Http.Json;
using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;
using static Zurqen.Api.Tests.Sesiones;

namespace Zurqen.Api.Tests;

/// <summary>RF-FIS-01: consulta de los catálogos del SAT por HTTP. El contenido lo prueba Zurqen.Fiscal.Tests.</summary>
public sealed class CatalogosSatApiTests(ZurqenApiFactory fabrica) : IClassFixture<ZurqenApiFactory>
{
    private const string FormasDePago = "/api/v1/fiscal/catalogos/FormaPago";
    private const string Contrasena = "contraseña de prueba larga";

    private async Task<(HttpClient Cliente, Guid EmpresaId)> EntrarComoVentas()
    {
        var persona = await CrearEmpresaConDireccion(fabrica);
        var correo = await AgregarPersona(persona.EmpresaId, Contrasena, Plantilla.Ventas);
        var cliente = Cliente(fabrica);
        Exigir(await IniciarSesion(cliente, correo, Contrasena), HttpStatusCode.OK);
        return (cliente, persona.EmpresaId);
    }

    [Fact]
    public async Task Ventas_consulta_un_catalogo_por_su_nombre()
    {
        var (ventas, _) = await EntrarComoVentas();

        var respuesta = await ventas.GetAsync($"{FormasDePago}?buscar=efectivo&limite=5");

        Exigir(respuesta, HttpStatusCode.OK);
        var pagina = await respuesta.Content.ReadFromJsonAsync<Pagina<ClaveSat>>(Json);
        Assert.NotNull(pagina);
        Assert.True(pagina.Elementos.Count <= 5);
    }

    [Fact]
    public async Task Ventas_pide_sugerencias_de_un_catalogo()
    {
        var (ventas, _) = await EntrarComoVentas();

        var respuesta = await ventas.GetAsync($"{FormasDePago}/sugerencias?buscar=efectivo");
        var vacia = await ventas.GetAsync($"{FormasDePago}/sugerencias");

        Exigir(respuesta, HttpStatusCode.OK);
        Assert.NotNull(await respuesta.Content.ReadFromJsonAsync<List<ClaveSat>>(Json));
        Exigir(vacia, HttpStatusCode.BadRequest);
        var problema = await vacia.Content.ReadFromJsonAsync<ValidationProblemDetails>(Json);
        Assert.Equal(["Escribe qué buscar, con hasta 100 caracteres."], problema!.Errors["buscar"]);
    }

    [Fact]
    public async Task Sin_el_permiso_recibe_403()
    {
        var (ventas, empresaId) = await EntrarComoVentas();
        await using (var db = Contexto(empresaId))
        {
            var funcion = db.Funciones.Single(f => f.Plantilla == Plantilla.Ventas);
            db.PermisosDeFuncion.Add(AjusteDePermiso.Crear(funcion.Id, Permiso.De(PermisoFiscal.VerCatalogosSat), false));
            await db.SaveChangesAsync();
        }

        var respuesta = await ventas.GetAsync(FormasDePago);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task Pide_las_vigentes_en_una_fecha_o_todas_pero_no_las_dos()
    {
        var (ventas, _) = await EntrarComoVentas();

        var enFecha = await ventas.GetAsync($"{FormasDePago}?vigentesAl=2026-01-01");
        var todas = await ventas.GetAsync($"{FormasDePago}?todas=true");
        var ambas = await ventas.GetAsync($"{FormasDePago}?vigentesAl=2026-01-01&todas=true");

        Assert.Equal(HttpStatusCode.OK, enFecha.StatusCode);
        Assert.Equal(HttpStatusCode.OK, todas.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, ambas.StatusCode);
        var problema = await ambas.Content.ReadFromJsonAsync<ValidationProblemDetails>(Json);
        Assert.Equal(["Pide las vigentes en una fecha o todas, no las dos cosas."], problema!.Errors["vigentesAl"]);
    }

    [Fact]
    public async Task Sin_sesion_recibe_401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Cliente(fabrica).GetAsync(FormasDePago)).StatusCode);
    }

    [Fact]
    public async Task Un_catalogo_que_no_existe_o_una_busqueda_larga_son_400()
    {
        var (ventas, _) = await EntrarComoVentas();

        var otro = await ventas.GetAsync("/api/v1/fiscal/catalogos/c_Colonia");
        var larga = await ventas.GetAsync($"{FormasDePago}?buscar={new string('a', 101)}");

        Assert.Equal(HttpStatusCode.BadRequest, otro.StatusCode);
        var inexistente = await otro.Content.ReadFromJsonAsync<ValidationProblemDetails>(Json);
        Assert.Equal(
            "\"c_Colonia\" no es un valor válido para catalogo. Usa uno de estos: RegimenFiscal, UsoCfdi, ClaveProdServ, "
            + "ClaveUnidad, CodigoPostal, Estado, FormaPago, MetodoPago, Moneda, Impuesto, TipoFactor, TasaOCuota, ObjetoImp, "
            + "TipoDeComprobante, Exportacion, TipoRelacion.",
            inexistente!.Detail);
        Assert.Equal([inexistente.Detail!], inexistente.Errors["catalogo"]);
        Assert.Equal(HttpStatusCode.BadRequest, larga.StatusCode);
        var problema = await larga.Content.ReadFromJsonAsync<ValidationProblemDetails>(Json);
        Assert.Equal(["La búsqueda no puede pasar de 100 caracteres."], problema!.Errors["buscar"]);
    }

    [Fact]
    public void Los_demas_modulos_tienen_la_consulta_de_catalogos()
    {
        using var alcance = fabrica.Services.CreateScope();

        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<ICatalogosSat>());
    }
}
