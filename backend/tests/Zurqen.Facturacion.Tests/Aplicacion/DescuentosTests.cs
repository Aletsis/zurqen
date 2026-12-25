using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Tests.Soporte;
using Zurqen.Fiscal.Contratos.Impuestos;

namespace Zurqen.Facturacion.Tests.Aplicacion;

/// <summary>RF-FAC-12: descuentos por partida y sobre el total, y quién puede darlos.</summary>
public sealed class DescuentosTests
{
    private const string SinPermiso = "Para dar descuentos necesitas el permiso Cambiar precios.";

    private readonly Escenario e = new() { CambiaPrecios = true };

    private static IReadOnlyDictionary<string, string[]> Errores<T>(Resultado<T> resultado) =>
        Assert.IsType<ErrorDeValidacion>(resultado.Error).Errores;

    private static DescuentoCapturado Porcentaje(string? valor) => new(TipoDeDescuento.Porcentaje, valor);

    private static DescuentoCapturado Pesos(string? valor) => new(TipoDeDescuento.Importe, valor);

    private PartidaCapturada Laptop(DescuentoCapturado? descuento = null, string cantidad = "1") =>
        new(e.Laptop.Id, cantidad, null, descuento);

    private Task<Resultado<FacturaCalculadaDto>> Calcular(DescuentoCapturado? delTotal, params PartidaCapturada[] partidas) =>
        new CalcularFacturaManejador(e.Facturas, e, e.Partidas)
            .ManejarAsync(new CalcularFactura(null, partidas, Descuento: delTotal), default);

    [Fact]
    public async Task Se_guarda_como_se_capturo_y_cada_partida_dice_cuanto_se_le_desconto()
    {
        var dto = (await e.CrearAsync(e.Captura(Laptop(Porcentaje("10.50")), Laptop()) with { Descuento = Pesos("189.5") })).Valor;

        Assert.Equal(Pesos("189.50"), dto.Descuento);
        Assert.Equal([Porcentaje("10.5"), null], dto.Partidas.Select(p => p.Descuento));
        Assert.Equal(["1000.00", "1000.00"], dto.Partidas.Select(p => p.Importe));
        // $105 propios más $89.50 de los $189.50, que se reparten entre $895 y $1,000.
        Assert.Equal(["194.50", "100.00"], dto.Partidas.Select(p => p.Descontado));
        Assert.Equal(("2000.00", "294.50", "1978.38"), (dto.Totales.Subtotal, dto.Totales.Descuento, dto.Totales.Total));
        var despues = Assert.IsType<FacturaEnBitacora>(Assert.Single(e.Bitacora.Registros).Despues);
        Assert.Equal((Pesos("189.50"), "294.50"), (despues.DescuentoDelTotal, despues.Descuento));
        Assert.Equal((Porcentaje("10.5"), "194.50"), (despues.Partidas[0].DescuentoPropio, despues.Partidas[0].Descuento));
    }

    [Fact]
    public async Task Al_calcular_los_importes_son_antes_del_descuento()
    {
        var calculada = (await Calcular(Porcentaje("50"), Laptop())).Valor;

        Assert.Equal(["1000.00"], calculada.Importes);
        Assert.Equal(("1000.00", "500.00", "580.00"), (calculada.Totales.Subtotal, calculada.Totales.Descuento, calculada.Totales.Total));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task Vacio_es_sin_descuento_y_no_exige_permiso(string? valor)
    {
        e.CambiaPrecios = false;

        var dto = (await e.CrearAsync(e.Captura(Laptop(Porcentaje(valor))) with { Descuento = Pesos(valor) })).Valor;

        Assert.Equal((null, "0.00", "1160.00"), (dto.Descuento, dto.Totales.Descuento, dto.Totales.Total));
        Assert.Null(Assert.Single(dto.Partidas).Descuento);
    }

    [Fact]
    public async Task Lo_que_no_es_un_numero_se_rechaza_en_su_campo()
    {
        Assert.Equal(["partidas.1.descuento"], Errores(await Calcular(null, Laptop(), Laptop(Porcentaje("diez")))).Keys);
        Assert.Equal(["descuento"], Errores(await Calcular(Pesos("10%"), Laptop())).Keys);
    }

    [Fact]
    public async Task Sin_el_permiso_no_se_da_ninguno()
    {
        e.CambiaPrecios = false;

        var errores = Errores(await Calcular(Pesos("1"), Laptop(), Laptop(Pesos("1"))));

        Assert.Equal(["descuento", "partidas.1.descuento"], errores.Keys.Order());
        Assert.All(errores.Values, mensajes => Assert.Equal([SinPermiso], mensajes));
        Assert.False((await e.CrearAsync(e.Captura(Laptop(Pesos("1"))))).EsExito);
    }

    [Fact]
    public async Task Sin_el_permiso_se_conservan_o_se_quitan_los_que_ya_tenia()
    {
        var mouse = Crear.Producto("Mouse", 50m);
        e.Productos.Add(mouse);
        var deMouse = new PartidaCapturada(mouse.Id, "1", null);
        var guardada = e.Captura(Laptop(Porcentaje("10")), deMouse) with { Descuento = Pesos("20") };
        var id = (await e.CrearAsync(guardada)).Valor.Id;
        e.CambiaPrecios = false;

        Assert.True((await e.EditarAsync(id, guardada with { Observaciones = "Nueva" })).EsExito);
        Assert.False((await e.EditarAsync(id, guardada with { Descuento = Pesos("21") })).EsExito);
        Assert.False((await e.EditarAsync(id, guardada with { Descuento = Porcentaje("20") })).EsExito);
        Assert.False((await e.EditarAsync(id, guardada with { Partidas = [Laptop(Porcentaje("11"))] })).EsExito);
        Assert.False((await e.EditarAsync(id, guardada with { Partidas = [deMouse with { Descuento = Porcentaje("10") }] })).EsExito);

        var sinDescuentos = (await e.EditarAsync(id, e.Captura(Laptop()))).Valor;
        Assert.Equal((null, "0.00"), (sinDescuentos.Descuento, sinDescuentos.Totales.Descuento));
    }

    [Fact]
    public async Task Cambiar_la_forma_de_capturarlo_es_un_cambio_aunque_valga_lo_mismo()
    {
        var id = (await e.CrearAsync(e.Captura(Laptop(Porcentaje("10"))))).Valor.Id;

        var dto = (await e.EditarAsync(id, e.Captura(Laptop(Pesos("100"))))).Valor;
        await e.EditarAsync(id, e.Captura(Laptop()) with { Descuento = Pesos("100") });
        await e.EditarAsync(id, e.Captura(Laptop()) with { Descuento = Porcentaje("10") });

        Assert.Equal(Pesos("100.00"), Assert.Single(dto.Partidas).Descuento);
        Assert.Equal(4, e.Bitacora.Registros.Count);
    }

    [Fact]
    public async Task Las_retenciones_van_sobre_el_importe_ya_descontado()
    {
        e.Emisor = Crear.EmisorEnResico;

        var dto = (await e.CrearAsync(e.Captura(Laptop()) with { Descuento = Porcentaje("20") })).Valor;

        Assert.Equal([new RetencionDto("001", "10.00")], dto.Totales.Retenciones);
        Assert.Equal("918.00", dto.Totales.Total);
    }
}
