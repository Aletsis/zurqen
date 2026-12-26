using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Facturacion.Aplicacion.Archivos;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Aplicacion;

/// <summary>RF-FAC-06: el XML y el PDF de una factura timbrada.</summary>
public sealed class ArchivosDeFacturaTests
{
    private const string ClaveSinExtension = "facturas/2026/12/2382712d-a6d0-024c-1dca-09b5fcb5b8eb";

    private readonly FacturasEnMemoria facturas = new();
    private readonly ArchivosEnMemoria almacen = new();
    private readonly CatalogosFalsos catalogos = new();
    private readonly PdfFalso pdf = new();
    private readonly Factura factura = Crear.Emitida();
    private readonly FacturaTimbrada timbrada;

    public ArchivosDeFacturaTests()
    {
        timbrada = new FacturaTimbrada(
            "F12",
            new DateTime(2026, 12, 31, 23, 5, 9),
            Guid.Parse("2382712D-A6D0-024C-1DCA-09B5FCB5B8EB"),
            Crear.Timbrado(factura),
            "Urgente",
            AmbienteDelPac.Pruebas,
            "facturas/logotipos/a.png",
            "Gracias.");
        facturas.Agregar(factura);
        facturas.Timbradas[factura.Id] = timbrada;
        almacen.Guardados["facturas/logotipos/a.png"] = [7];
    }

    private ArchivosDeFactura Archivos => new(facturas, almacen, catalogos, pdf);

    private Task<Resultado<ArchivoDeFactura>> Xml(Guid id) =>
        new DescargarXmlManejador(facturas).ManejarAsync(new DescargarXml(id), default);

    private Task<Resultado<ArchivoDeFactura>> Pdf(Guid id) =>
        new DescargarPdfManejador(facturas, Archivos).ManejarAsync(new DescargarPdf(id), default);

    [Fact]
    public async Task Guarda_los_dos_en_la_carpeta_de_su_mes()
    {
        await Archivos.GuardarAsync(factura.Id, default);

        Assert.Equal(timbrada.Xml, almacen.Guardados[$"{ClaveSinExtension}.xml"]);
        Assert.Equal([1], almacen.Guardados[$"{ClaveSinExtension}.pdf"]);
        var pedido = Assert.Single(pdf.Pedidos);
        Assert.Equal(
            ("F12", "Urgente", "Gracias.", true), (pedido.Cfdi.Folio, pedido.Observaciones, pedido.Textos, pedido.SinValidez));
        Assert.Equal([7], pedido.Logotipo!);
    }

    [Fact]
    public async Task Las_descripciones_son_las_del_dia_en_que_se_emitio()
    {
        await Archivos.GuardarAsync(factura.Id, default);

        Assert.Equal([new DateOnly(2026, 12, 31)], catalogos.Fechas);
        var sat = pdf.Pedidos[0].Descripciones;
        (CatalogoSat, string)[] claves =
        [
            (CatalogoSat.RegimenFiscal, "601"), (CatalogoSat.MetodoPago, "PUE"), (CatalogoSat.FormaPago, "03"),
            (CatalogoSat.Moneda, "MXN"), (CatalogoSat.TipoDeComprobante, "I"), (CatalogoSat.Exportacion, "01"),
            (CatalogoSat.ClaveUnidad, "H87"), (CatalogoSat.ObjetoImp, "02"),
        ];
        Assert.All(claves, c => Assert.Equal($"{c.Item2} - {c.Item1} {c.Item2}", sat.Con(c.Item1, c.Item2)));
        // Ya no está en el catálogo.
        Assert.Equal("G03", sat.Con(CatalogoSat.UsoCfdi, "G03"));
    }

    [Fact]
    public async Task De_produccion_y_sin_logotipo()
    {
        facturas.Timbradas[factura.Id] = timbrada with { Ambiente = AmbienteDelPac.Produccion, Logotipo = null };

        await Archivos.GuardarAsync(factura.Id, default);

        Assert.Equal((false, null), (pdf.Pedidos[0].SinValidez, pdf.Pedidos[0].Logotipo));
    }

    [Fact]
    public async Task El_PDF_se_hace_una_sola_vez_y_si_se_pierde_se_vuelve_a_hacer()
    {
        var primero = (await Pdf(factura.Id)).Valor;
        var segundo = (await Pdf(factura.Id)).Valor;
        Assert.Equal("F12_2382712D-A6D0-024C-1DCA-09B5FCB5B8EB.pdf", primero.Nombre);
        Assert.Equal(primero.Contenido, segundo.Contenido);
        Assert.Single(pdf.Pedidos);

        almacen.Guardados.Remove($"{ClaveSinExtension}.pdf");
        Assert.Equal([2], (await Pdf(factura.Id)).Valor.Contenido);
    }

    [Fact]
    public async Task El_XML_sale_de_la_base_aunque_su_archivo_diga_otra_cosa()
    {
        almacen.Guardados[$"{ClaveSinExtension}.xml"] = [0];

        var xml = (await Xml(factura.Id)).Valor;

        Assert.Equal("F12_2382712D-A6D0-024C-1DCA-09B5FCB5B8EB.xml", xml.Nombre);
        Assert.Equal(timbrada.Xml, xml.Contenido);
    }

    [Fact]
    public async Task Sin_timbre_no_hay_archivos()
    {
        facturas.Timbradas.Clear();
        var sinTimbre = new ErrorDeConflicto("La factura todavía no está timbrada, así que no tiene XML ni PDF.");

        Assert.Equal(sinTimbre, (await Xml(factura.Id)).Error);
        Assert.Equal(sinTimbre, (await Pdf(factura.Id)).Error);
        Assert.IsType<ErrorNoEncontrado>((await Xml(Guid.CreateVersion7())).Error);
        Assert.IsType<ErrorNoEncontrado>((await Pdf(Guid.CreateVersion7())).Error);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Archivos.GuardarAsync(factura.Id, default));
    }
}
