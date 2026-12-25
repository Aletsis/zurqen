using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Aplicacion;

/// <summary>RF-FIS-03: las retenciones se proponen según el emisor, el cliente y el producto, y la de ISR se puede quitar.</summary>
public sealed class RetencionesTests
{
    private readonly Escenario e = new() { Emisor = Crear.EmisorEnResico };
    private readonly ProductoDeEmpresa consultoria =
        Crear.Producto("Consultoría", 10000m) with { RetencionDeIva = RetencionDeIva.DosTercerasPartes };

    public RetencionesTests() => e.Productos.Add(consultoria);

    private PartidaCapturada Laptop => new(e.Laptop.Id, "10", null);

    private PartidaCapturada Consultoria => new(consultoria.Id, "1", null);

    private static (string Retenciones, string Total) Resumen(TotalesDto t) =>
        (string.Join(", ", t.Retenciones.Select(r => $"{r.Impuesto} {r.Importe}")), t.Total);

    private async Task<IReadOnlyList<string>> AvisosDe(Guid id) => (await e.ObtenerAsync(id)).Valor.Avisos;

    [Fact]
    public async Task Se_proponen_las_de_los_ejemplos_de_diseno()
    {
        var producto = await e.CalcularParaAsync(e.Cliente.Id, false, Laptop);
        var servicio = await e.CalcularParaAsync(e.Cliente.Id, false, Consultoria);

        Assert.Equal(("001 125.00", "11475.00"), Resumen(producto.Totales));
        Assert.Equal(("001 125.00, 002 1066.67", "10408.33"), Resumen(servicio.Totales));
        Assert.True(producto.TocaRetencionDeIsr);
    }

    [Fact]
    public async Task Quitar_la_de_ISR_no_quita_la_de_IVA()
    {
        var calculada = await e.CalcularParaAsync(e.Cliente.Id, true, Consultoria);

        Assert.Equal(("002 1066.67", "10533.33"), Resumen(calculada.Totales));
        Assert.True(calculada.TocaRetencionDeIsr);
    }

    [Fact]
    public async Task Sin_una_persona_moral_a_quien_facturarle_no_hay_retenciones()
    {
        var fisica = Crear.Cliente("Ana", "LOPA850630AB1");
        var sinDatos = Crear.Cliente("Prospecto") with { DatosFiscales = null };
        e.Clientes.AddRange([fisica, sinDatos]);

        foreach (var cliente in new Guid?[] { null, Guid.CreateVersion7(), fisica.Id, sinDatos.Id })
        {
            var calculada = await e.CalcularParaAsync(cliente, false, Consultoria);

            Assert.Equal((string.Empty, "11600.00"), Resumen(calculada.Totales));
            Assert.False(calculada.TocaRetencionDeIsr);
        }
    }

    [Fact]
    public async Task Lo_que_no_desglosa_impuestos_no_lleva_retenciones()
    {
        var sinObjeto = Crear.Producto("Donativo", 100m) with { ObjetoImp = "01", Impuestos = [] };
        e.Productos.Add(sinObjeto);
        var donativo = new PartidaCapturada(sinObjeto.Id, "1", null);

        var solo = await e.CalcularParaAsync(e.Cliente.Id, false, donativo);
        Assert.Equal((string.Empty, "100.00"), Resumen(solo.Totales));
        Assert.False(solo.TocaRetencionDeIsr);

        var conOtra = await e.CalcularParaAsync(e.Cliente.Id, false, donativo, Laptop);
        Assert.Equal("001 125.00", Resumen(conOtra.Totales).Retenciones);
        Assert.True(conOtra.TocaRetencionDeIsr);
    }

    [Fact]
    public async Task Un_exento_lleva_la_de_ISR_y_no_la_de_IVA()
    {
        var renta = Crear.Producto("Renta", 1000m, Crear.IvaExento) with { RetencionDeIva = RetencionDeIva.DosTercerasPartes };
        e.Productos.Add(renta);

        var calculada = await e.CalcularParaAsync(e.Cliente.Id, false, new PartidaCapturada(renta.Id, "1", null));

        Assert.Equal(("001 12.50", "987.50"), Resumen(calculada.Totales));
    }

    [Fact]
    public async Task Quien_factura_puede_quitar_la_de_ISR_y_queda_en_la_bitacora()
    {
        var propuesta = (await e.CrearAsync(e.Captura(Laptop))).Valor;
        Assert.False(propuesta.RetencionDeIsrQuitada);
        Assert.Equal("001 125.00", Resumen(propuesta.Totales).Retenciones);

        var quitada = (await e.EditarAsync(propuesta.Id, e.Captura(Laptop) with { QuitarRetencionDeIsr = true })).Valor;

        Assert.True(quitada.RetencionDeIsrQuitada);
        Assert.Equal((string.Empty, "11600.00"), Resumen(quitada.Totales));
        // Quitarla no impide timbrar.
        Assert.Empty(quitada.Avisos);
        var registro = e.Bitacora.Registros[^1];
        Assert.False(Assert.IsType<FacturaEnBitacora>(registro.Antes).RetencionDeIsrQuitada);
        Assert.True(Assert.IsType<FacturaEnBitacora>(registro.Despues).RetencionDeIsrQuitada);
        Assert.True((await e.EmitirAsync(propuesta.Id)).EsExito);
    }

    [Fact]
    public async Task Quitarla_de_una_factura_a_la_que_no_le_toca_no_se_guarda()
    {
        e.Emisor = Crear.EmisorEnResico with { SinRetencionDeIsr = true };

        var dto = (await e.CrearAsync(e.Captura(Laptop) with { QuitarRetencionDeIsr = true })).Valor;

        Assert.False(dto.RetencionDeIsrQuitada);
        Assert.Empty(dto.Totales.Retenciones);
    }

    [Fact]
    public async Task Si_cambia_lo_que_le_toca_hay_que_guardarla_otra_vez_antes_de_timbrar()
    {
        const string aviso =
            "Las retenciones de Consultoría cambiaron. Guarda otra vez el borrador para usar los datos nuevos.";
        var id = (await e.CrearAsync(e.Captura(Consultoria))).Valor.Id;
        Assert.Empty(await AvisosDe(id));

        e.Emisor = Crear.EmisorEnResico with { SinRetencionDeIsr = true };
        Assert.Equal([aviso], await AvisosDe(id));
        Assert.False((await e.EmitirAsync(id)).EsExito);

        e.Emisor = Crear.EmisorEnResico;
        e.Cambiar(consultoria with { RetencionDeIva = RetencionDeIva.Ninguna });
        Assert.Equal([aviso], await AvisosDe(id));

        Assert.Empty((await e.EditarAsync(id, e.Captura(Consultoria))).Valor.Avisos);
    }

    [Fact]
    public async Task Las_reglas_del_SAT_revisan_las_retenciones_que_se_guardaron()
    {
        await e.CrearAsync(e.Captura(Consultoria));

        Assert.Equal([0.0125m, 0.106667m], Assert.Single(e.Revisado!.Partidas).Retenciones.Select(r => r.Tasa));
    }
}
