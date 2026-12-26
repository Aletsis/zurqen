using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Aplicacion;

/// <summary>RF-FAC-14 y 15: capturar, corregir y emitir la factura global.</summary>
public sealed class FacturaGlobalTests
{
    private readonly Escenario e = new();

    private static VentaCapturada Venta(string? folio = "T-1", string? total = "116", IvaDeVenta? iva = IvaDeVenta.Tasa16) =>
        new(folio, total, iva);

    private async Task<FacturaDto> Guardada(params VentaCapturada?[] ventas) =>
        (await e.CrearGlobalAsync(e.CapturaGlobal(ventas))).Valor;

    private static IEnumerable<(string, string)> Errores<T>(Resultado<T> resultado) =>
        Assert.IsType<ErrorDeValidacion>(resultado.Error).Errores.Select(x => (x.Key, Assert.Single(x.Value)));

    [Fact]
    public async Task Se_guarda_al_publico_en_general_con_el_IVA_de_cada_venta_separado()
    {
        var dto = await Guardada(Venta(" T-1 ", "1,160.00"), Venta("T-2", "108", IvaDeVenta.Tasa8), Venta("T-3", "50", IvaDeVenta.Tasa0), Venta("T-4", "20", IvaDeVenta.Exento));

        Assert.Equal(new ClienteDeFacturaDto(null, "Público en general", "XAXX010101000", "PUBLICO EN GENERAL"), dto.Cliente);
        Assert.Equal(("S01", "PUE", "01"), (dto.UsoCfdi, dto.MetodoPago, dto.FormaPago));
        Assert.Equal((Periodicidad.Mensual, 12, 2026), (dto.Global!.Periodicidad, dto.Global.Mes, dto.Global.Anio));
        Assert.Equal(
            [
                new VentaDto("T-1", "1160.00", IvaDeVenta.Tasa16),
                new VentaDto("T-2", "108.00", IvaDeVenta.Tasa8),
                new VentaDto("T-3", "50.00", IvaDeVenta.Tasa0),
                new VentaDto("T-4", "20.00", IvaDeVenta.Exento),
            ],
            dto.Global.Ventas);
        Assert.Empty(dto.Partidas);
        Assert.Equal(("1170.00", "1338.00"), (dto.Totales.Subtotal, dto.Totales.Total));
        Assert.Equal(["160.00", "8.00", "0.00", null], dto.Totales.Traslados.Select(t => t.Importe));
        Assert.Empty(dto.Avisos);

        var partida = e.Facturas.Guardadas[0].Partidas[0];
        Assert.Equal(
            ("Venta", "T-1", "01010101", "ACT", "02", 1m, 1000m),
            (partida.Descripcion, partida.NumeroIdentificacion, partida.ClaveProdServ, partida.ClaveUnidad, partida.ObjetoImp, partida.Cantidad,
                partida.ValorUnitario));
        var registro = Assert.IsType<FacturaEnBitacora>(Assert.Single(e.Bitacora.Registros).Despues);
        Assert.Equal((null, "Mensual 2026-12"), (registro.ClienteId, registro.PeriodoGlobal));
    }

    [Fact]
    public async Task Dice_todo_lo_que_falta_en_su_campo()
    {
        var vacia = await e.CrearGlobalAsync(new FacturaGlobalCapturada(null, null, null, null, null, null, null, null));

        Assert.Equal(
            ["anio", "formaPago", "mes", "periodicidad", "serieId", "sucursalId", "ventas"],
            Errores(vacia).Select(x => x.Item1).Order(StringComparer.Ordinal));
        Assert.Contains(("ventas", "Agrega al menos una venta."), Errores(vacia));
        Assert.Empty(e.Facturas.Guardadas);
    }

    [Fact]
    public async Task Revisa_cada_venta()
    {
        var resultado = await e.CrearGlobalAsync(e.CapturaGlobal(
            Venta(" ", "0", null), null, Venta("A|1", "abc"), Venta("a-1"), Venta("A-1"), Venta("A-1", iva: IvaDeVenta.Tasa0), Venta(new string('9', 101), "1.005"), Venta(new string('9', 100), iva: (IvaDeVenta)9)));

        const string sinTotal = "El total debe ser mayor que cero, con hasta 12 enteros y 2 decimales.";
        const string sinFolio = "Escribe el folio de la venta, de hasta 100 caracteres.";
        const string sinIva = "Elige el IVA que incluye la venta.";
        var errores = Errores(resultado).ToDictionary();
        Assert.Equal(
            [
                "ventas.0.folio", "ventas.0.iva", "ventas.0.total", "ventas.1.folio", "ventas.1.iva", "ventas.1.total", "ventas.2.folio",
                "ventas.2.total", "ventas.4.folio", "ventas.6.folio", "ventas.6.total", "ventas.7.iva",
            ],
            errores.Keys.Order(StringComparer.Ordinal));
        Assert.Equal((sinFolio, sinIva, sinTotal), (errores["ventas.0.folio"], errores["ventas.0.iva"], errores["ventas.0.total"]));
        Assert.Equal((sinFolio, sinIva, sinTotal), (errores["ventas.6.folio"], errores["ventas.7.iva"], errores["ventas.6.total"]));
        Assert.Equal("La venta A-1 está repetida con el mismo IVA. Déjala una sola vez.", errores["ventas.4.folio"]);
    }

    [Fact]
    public async Task Admite_dos_mil_ventas_y_no_mas()
    {
        var ventas = Enumerable.Range(1, 2001).Select(i => Venta($"T-{i}")).ToArray();

        Assert.Equal("232000.00", (await Guardada(ventas[..2000])).Totales.Total);
        Assert.Equal(
            [("ventas", "Una factura global admite hasta 2,000 ventas. Repártelas en periodos más cortos.")],
            Errores(await e.CrearGlobalAsync(e.CapturaGlobal(ventas))));
    }

    [Fact]
    public async Task La_sucursal_y_la_serie_se_revisan_como_en_las_demas()
    {
        var ajena = e.Serie with { Id = Guid.CreateVersion7(), SucursalId = Guid.CreateVersion7() };
        e.Series.Add(ajena);

        Assert.Equal(
            [("serieId", "La serie F no es de Matriz. Elige otra serie.")],
            Errores(await e.CrearGlobalAsync(e.CapturaGlobal() with { SerieId = ajena.Id })));
    }

    [Fact]
    public async Task Una_venta_no_va_en_dos_facturas_globales_de_la_misma_sucursal()
    {
        var primera = await Guardada(Venta("A-1"), Venta("A-2"));

        Assert.Equal(
            [("ventas.1.folio", "La venta a-2 ya está en otro borrador de factura global.")],
            Errores(await e.CrearGlobalAsync(e.CapturaGlobal(Venta("A-3"), Venta("a-2")))));

        await e.EmitirAsync(primera.Id);
        Assert.Equal(
            [("ventas.0.folio", "La venta A-1 ya está en la factura global F1.")],
            Errores(await e.CrearGlobalAsync(e.CapturaGlobal(Venta("A-1")))));

        var norte = e.Matriz with { Id = Guid.CreateVersion7(), Nombre = "Norte" };
        var serie = e.Serie with { Id = Guid.CreateVersion7(), SucursalId = norte.Id };
        e.Sucursales.Add(norte);
        e.Series.Add(serie);
        Assert.True((await e.CrearGlobalAsync(e.CapturaGlobal(Venta("A-1")) with { SucursalId = norte.Id, SerieId = serie.Id })).EsExito);
    }

    [Fact]
    public async Task Quitar_la_venta_o_descartar_la_factura_la_libera()
    {
        var dto = await Guardada(Venta("A-1"), Venta("A-2"), Venta("A-2", iva: IvaDeVenta.Tasa0));
        var factura = e.Facturas.Guardadas[0];
        var conservada = factura.VentasApartadas.Single(v => v.Folio == "A-2");
        Assert.Equal(2, factura.VentasApartadas.Count);

        Assert.True((await e.EditarGlobalAsync(dto.Id, e.CapturaGlobal(Venta("A-2"), Venta("A-3")))).EsExito);
        Assert.Equal(["A-2", "A-3"], factura.VentasApartadas.Select(v => v.Folio));
        Assert.Same(conservada, factura.VentasApartadas[0]);
        Assert.True((await e.CrearGlobalAsync(e.CapturaGlobal(Venta("A-1")))).EsExito);

        await e.EmitirAsync(dto.Id);
        factura.Rechazar("CFDI40", "No");
        Assert.True((await e.DescartarAsync(dto.Id)).EsExito);
        Assert.Empty(factura.VentasApartadas);
        Assert.Equal(["A-2", "A-3"], (await e.ObtenerAsync(dto.Id)).Valor.Global!.Ventas.Select(v => v.Folio));
        Assert.True((await e.CrearGlobalAsync(e.CapturaGlobal(Venta("A-3")))).EsExito);
    }

    [Fact]
    public async Task Al_cambiar_de_sucursal_el_borrador_se_lleva_sus_ventas()
    {
        var dto = await Guardada(Venta("A-1"));
        var norte = new Nucleo.Contratos.Sucursales.SucursalDeEmpresa(Guid.CreateVersion7(), "NORTE", "Norte", "22000", true);
        var serie = e.Serie with { Id = Guid.CreateVersion7(), SucursalId = norte.Id };
        e.Sucursales.Add(norte);
        e.Series.Add(serie);

        await e.EditarGlobalAsync(dto.Id, e.CapturaGlobal(Venta("A-1")) with { SucursalId = norte.Id, SerieId = serie.Id });

        Assert.Equal((norte.Id, "22000"), (Assert.Single(e.Facturas.Guardadas[0].VentasApartadas).SucursalId, e.Facturas.Guardadas[0].CodigoPostal));
        Assert.True((await e.CrearGlobalAsync(e.CapturaGlobal(Venta("A-1")))).EsExito);
    }

    [Fact]
    public async Task Editar_sin_cambios_no_guarda_y_cambiar_el_periodo_si()
    {
        var dto = await Guardada();
        await e.EditarGlobalAsync(dto.Id, e.CapturaGlobal());
        Assert.Equal(1, e.Unidad.Guardados);

        var otra = await e.EditarGlobalAsync(dto.Id, e.CapturaGlobal() with { Mes = 11 });

        Assert.Equal((2, 11), (e.Unidad.Guardados, otra.Valor.Global!.Mes));
    }

    [Fact]
    public async Task Una_factura_no_cambia_de_tipo()
    {
        var global = await Guardada();
        var normal = (await e.CrearAsync(e.Captura())).Valor;

        Assert.Equal(
            new ErrorDeConflicto("Esta es una factura global: se edita con sus ventas, no con un cliente."),
            (await e.EditarAsync(global.Id, e.Captura())).Error);
        Assert.Equal(
            new ErrorDeConflicto("Esta factura es de un cliente, no es una factura global."),
            (await e.EditarGlobalAsync(normal.Id, e.CapturaGlobal())).Error);
        Assert.Null(normal.Global);
    }

    [Fact]
    public async Task Avisa_si_cambio_el_codigo_postal_de_la_sucursal_o_si_el_periodo_no_se_admite()
    {
        var dto = await Guardada();
        e.Sucursales[0] = e.Matriz with { CodigoPostal = "22000" };
        Assert.Equal(
            ["El código postal de Matriz cambió. Guarda otra vez el borrador para usar los datos nuevos."],
            (await e.ObtenerAsync(dto.Id)).Valor.Avisos);

        e.ErrorDeLasReglas = ErrorDeValidacion.EnCampo("formaPago", "La forma no sirve.");
        var futura = await e.EditarGlobalAsync(dto.Id, e.CapturaGlobal() with { Mes = 1, Anio = 2027 });
        Assert.Equal(
            ["El periodo de la factura global todavía no empieza. Corrige el mes o el año.", "La forma no sirve."], futura.Valor.Avisos);
    }

    [Fact]
    public async Task Las_reglas_del_SAT_se_revisan_una_vez_por_cada_IVA()
    {
        e.ErrorDeLasReglas = ErrorDeValidacion.EnCampo("partidas.1.claveProdServ", "No se admite.");

        var dto = await Guardada(Venta("T-1"), Venta("T-2"), Venta("T-3", iva: IvaDeVenta.Tasa8), Venta("T-4", iva: IvaDeVenta.Tasa8));

        Assert.Equal(2, e.Revisado!.Partidas.Count);
        Assert.Equal(["Venta T-3: No se admite."], dto.Avisos);
    }

    [Fact]
    public async Task Se_emite_como_cualquier_factura_y_ya_no_se_edita()
    {
        var dto = await Guardada();

        var emitida = (await e.EmitirAsync(dto.Id)).Valor;

        Assert.Equal((EstadoDeFactura.PorTimbrar, "F1"), (emitida.Estado, emitida.Emision!.Folio));
        Assert.Equal("La factura ya se emitió con el folio F1 y no se puede cambiar.", (await e.EditarGlobalAsync(dto.Id, e.CapturaGlobal())).Error!.Mensaje);
    }

    [Fact]
    public async Task Calcula_los_totales_sin_guardar()
    {
        var manejador = new CalcularFacturaGlobalManejador(e.PreparacionGlobal);

        Assert.Equal("116.00", (await manejador.ManejarAsync(new CalcularFacturaGlobal([Venta()]), default)).Valor.Total);
        Assert.Equal(
            [("ventas", "Agrega al menos una venta.")], Errores(await manejador.ManejarAsync(new CalcularFacturaGlobal(null), default)));
        Assert.Empty(e.Facturas.Guardadas);
    }
}
