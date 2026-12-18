using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Aplicacion.Series;
using Zurqen.Nucleo.Contratos.Folios;
using static Zurqen.Api.Tests.Sesiones;

namespace Zurqen.Api.Tests;

/// <summary>RF-NUC-09 de punta a punta: series de la empresa activa y toma de folios con los servicios del host.</summary>
public sealed class SeriesApiTests(ZurqenApiFactory fabrica) : IClassFixture<ZurqenApiFactory>
{
    private const string Ruta = "/api/v1/nucleo/series";

    private static async Task<T> Leer<T>(HttpResponseMessage respuesta, HttpStatusCode esperado = HttpStatusCode.OK)
    {
        Exigir(respuesta, esperado);
        return (await respuesta.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static async Task<HttpResponseMessage> Crear(
        HttpClient cliente, string prefijo, TipoDocumento tipo = TipoDocumento.Factura) =>
        await cliente.PostAsJsonAsync(Ruta, new CrearSerie(await MatrizDe(cliente), tipo, prefijo), Json);

    private static async Task<SerieDto> Creada(HttpClient cliente, string prefijo) =>
        await Leer<SerieDto>(await Crear(cliente, prefijo), HttpStatusCode.Created);

    private static Task<HttpResponseMessage> Accion(HttpClient cliente, SerieDto serie, string accion) =>
        cliente.PostAsync($"{Ruta}/{serie.Id}/{accion}", null);

    /// <summary>Toma un folio como lo hará otro módulo: pide el puerto al host y guarda con la unidad de trabajo.</summary>
    private async Task<FolioTomado> Tomar(Guid empresaId, Guid serieId)
    {
        await using var alcance = fabrica.Services.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<EmpresaActual>().Establecer(empresaId);
        var tomado = await alcance.ServiceProvider.GetRequiredService<IFoliador>()
            .TomarSiguienteAsync(serieId, TipoDocumento.Factura, default);
        Assert.True((await alcance.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>()
            .GuardarCambiosAsync(default)).EsExito);
        return tomado.Valor;
    }

    [Fact]
    public async Task Cada_empresa_ve_solo_sus_series()
    {
        var (a, _) = await ConSesion(fabrica);
        var (b, _) = await ConSesion(fabrica);
        var respuesta = await Crear(a, "a");
        var deA = await Leer<SerieDto>(respuesta, HttpStatusCode.Created);
        await Creada(b, "B");

        var pagina = await Leer<Pagina<SerieDto>>(await a.GetAsync(Ruta));

        Assert.Equal($"{Ruta}/{deA.Id}", respuesta.Headers.Location?.ToString());
        Assert.Equal(
            new SerieDto(deA.Id, await MatrizDe(a), TipoDocumento.Factura, "A", 1, true, true), deA);
        Assert.Equal([deA], pagina.Elementos);
        Assert.Null(pagina.SiguienteCursor);
        Assert.Equal(deA, await Leer<SerieDto>(await a.GetAsync(respuesta.Headers.Location)));
        Exigir(await b.GetAsync(respuesta.Headers.Location), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Lista_por_paginas_y_por_sucursal()
    {
        var (a, _) = await ConSesion(fabrica);
        foreach (var prefijo in new[] { "A", "B", "C" })
        {
            await Creada(a, prefijo);
        }

        var primera = await Leer<Pagina<SerieDto>>(await a.GetAsync($"{Ruta}?limite=2&sucursalId={await MatrizDe(a)}"));
        var segunda = await Leer<Pagina<SerieDto>>(await a.GetAsync($"{Ruta}?limite=2&cursor={primera.SiguienteCursor}"));
        var deOtra = await Leer<Pagina<SerieDto>>(await a.GetAsync($"{Ruta}?sucursalId={Guid.NewGuid()}"));

        Assert.Equal(2, primera.Elementos.Count);
        Assert.Single(segunda.Elementos);
        Assert.Null(segunda.SiguienteCursor);
        Assert.Empty(deOtra.Elementos);
    }

    [Fact]
    public async Task Se_edita_se_elige_predeterminada_y_se_desactiva_y_queda_en_la_bitacora()
    {
        var (a, _) = await ConSesion(fabrica);
        var primera = await Creada(a, "A");
        var segunda = await Creada(a, "X");

        var editada = await Leer<SerieDto>(
            await a.PutAsJsonAsync($"{Ruta}/{segunda.Id}", new CambiosDeSerie("b"), Json));
        var negada = await Leer<ProblemDetails>(
            await Accion(a, primera, "desactivar"), HttpStatusCode.UnprocessableEntity);
        var elegida = await Leer<SerieDto>(await Accion(a, segunda, "predeterminada"));
        var desactivada = await Leer<SerieDto>(await Accion(a, primera, "desactivar"));
        var activada = await Leer<SerieDto>(await Accion(a, primera, "activar"));

        Assert.Equal(segunda with { Prefijo = "B" }, editada);
        Assert.Equal(
            "A es la serie predeterminada para facturas; elige otra antes de desactivarla.", negada.Detail);
        Assert.Equal(editada with { Predeterminada = true }, elegida);
        Assert.Equal(primera with { Activa = false, Predeterminada = false }, desactivada);
        Assert.Equal(primera with { Predeterminada = false }, activada);
        var registros = await Leer<Pagina<RegistroDeBitacoraDto>>(await a.GetAsync("/api/v1/nucleo/bitacora"));
        Assert.Equal(
            ["serie.activada", "serie.desactivada", "serie.predeterminada-elegida", "serie.editada", "serie.creada",
                "serie.creada"],
            registros.Elementos.Take(6).Select(r => r.Accion));
        Assert.Equal("MATRIZ", registros.Elementos[0].Despues!.Value.GetProperty("sucursal").GetString());
    }

    [Fact]
    public async Task Los_rechazos_dicen_que_corregir()
    {
        var (a, _) = await ConSesion(fabrica);
        var serie = await Creada(a, "A");

        var repetida = await Leer<ProblemDetails>(await Crear(a, "a"), HttpStatusCode.Conflict);
        var sinSucursal = await Leer<ValidationProblemDetails>(
            await a.PostAsJsonAsync(Ruta, new { tipoDocumento = "Factura", prefijo = "B" }, Json),
            HttpStatusCode.BadRequest);
        await Leer<SerieDto>(await Accion(a, serie, "desactivar"));
        var desactivada = await Leer<ProblemDetails>(
            await Accion(a, serie, "predeterminada"), HttpStatusCode.UnprocessableEntity);

        Assert.Equal("Ya hay otra serie A para facturas en la empresa.", repetida.Detail);
        Assert.Equal(["sucursalId"], sinSucursal.Errors.Keys);
        Assert.Equal("La serie A está desactivada; actívala antes de hacerla predeterminada.", desactivada.Detail);
        Exigir(await Accion(a, serie with { Id = Guid.NewGuid() }, "activar"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Los_demas_modulos_toman_folios_y_con_ellos_el_prefijo_queda_fijo()
    {
        var (a, persona) = await ConSesion(fabrica);
        var serie = await Creada(a, "F");

        Assert.Equal(new FolioTomado(serie.Id, serie.SucursalId, "F", 1), await Tomar(persona.EmpresaId, serie.Id));
        Assert.Equal(2, (await Tomar(persona.EmpresaId, serie.Id)).Folio);

        Assert.Equal(serie with { SiguienteFolio = 3 }, await Leer<SerieDto>(await a.GetAsync($"{Ruta}/{serie.Id}")));
        var negada = await Leer<ProblemDetails>(
            await a.PutAsJsonAsync($"{Ruta}/{serie.Id}", new CambiosDeSerie("G"), Json),
            HttpStatusCode.UnprocessableEntity);
        Assert.Equal(
            "La serie F ya tiene folios tomados y su prefijo no se puede cambiar; desactívala y crea otra.", negada.Detail);
    }
}
