using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Facturacion.Aplicacion.Archivos;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Infraestructura.Archivos;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Infraestructura;

/// <summary>RF-FAC-06: lo que dice el PDF, leído del PDF.</summary>
public sealed class PdfDeFacturaTests
{
    private static readonly DescripcionesDelSat Sat = new(new Dictionary<(CatalogoSat, string), string>
    {
        [(CatalogoSat.RegimenFiscal, "601")] = "General de Ley",
        [(CatalogoSat.UsoCfdi, "G03")] = "Gastos en general",
        [(CatalogoSat.MetodoPago, "PUE")] = "Pago en una sola exhibición",
        [(CatalogoSat.FormaPago, "03")] = "Transferencia",
        [(CatalogoSat.Moneda, "MXN")] = "Peso Mexicano",
        [(CatalogoSat.TipoDeComprobante, "I")] = "Ingreso",
        [(CatalogoSat.Exportacion, "01")] = "No aplica",
        [(CatalogoSat.ObjetoImp, "02")] = "Sí objeto",
        [(CatalogoSat.ClaveUnidad, "H87")] = "Pieza",
    });

    private static FacturaPorImprimir Factura(params ProductoDeEmpresa[] productos) =>
        new(CfdiImpreso.Leer(Crear.Timbrado(Crear.Emitida(null, productos))), Sat, null, null, false);

    private static PdfDocument Abrir(FacturaPorImprimir factura) =>
        PdfDocument.Open(new PdfDeFactura(NullLogger<PdfDeFactura>.Instance).Generar(factura));

    /// <summary>Sin espacios: dónde se corta cada renglón depende del ancho.</summary>
    private static string Junto(string texto) => Regex.Replace(texto, @"\s", "");

    private static string Texto(PdfDocument pdf) => Junto(string.Concat(pdf.GetPages().Select(p => p.Text)));

    private static void Dice(string texto, params string[] partes) =>
        Assert.All(partes, parte => Assert.Contains(Junto(parte), texto));

    [Fact]
    public void RF_FAC_14_la_factura_global_dice_su_periodo_y_las_demas_no()
    {
        using var global = Abrir(new(CfdiImpreso.Leer(Crear.Timbrado(Crear.GlobalEmitida())), Sat, null, null, false));
        using var normal = Abrir(Factura());

        Dice(Texto(global), "CLIENTE PUBLICO EN GENERAL", "Factura global: Mensual, diciembre de 2026", "Venta No. de identificación: T-1");
        Assert.DoesNotContain("Facturaglobal", Texto(normal));
    }

    [Fact]
    public void Lleva_los_datos_del_comprobante_con_sus_descripciones()
    {
        var factura = Factura(
            Crear.Producto("Honorarios de diseño", 1234.567891m, Crear.Iva16, Crear.RetencionDeIsr, Crear.RetencionDeIva),
            Crear.Producto("Libro", 100m, Crear.IvaExento) with { NumeroIdentificacion = null });
        using var pdf = Abrir(factura with { Observaciones = "Entregar en almacén" });
        var texto = Texto(pdf);

        Dice(
            texto,
            "FACTURA F12", $"Folio fiscal: {factura.Cfdi.Timbre.Uuid}", "Emisión: 31/12/2026 23:05:09", "Certificación: 05/01/2027 10:00:00",
            "RFC: ABC010101AB1", "Lugar de expedición: 22000");
        Dice(
            texto,
            "CLIENTE ACEROS DEL NORTE RFC: XYZ010101AB1 Régimen fiscal: 601 - General de Ley Código postal: 64000",
            "Uso del CFDI: G03 - Gastos en general");
        Dice(
            texto,
            "COMPROBANTE Tipo: I - Ingreso", "Método de pago: PUE - Pago en una sola exhibición", "Forma de pago: 03 - Transferencia",
            "Moneda: MXN - Peso Mexicano", "Exportación: 01 - No aplica");
        Dice(texto, "Clave", "Cantidad", "Unidad", "Descripción", "Precio unitario", "Importe");
        Dice(
            texto,
            "43211503", "H87 - Pieza", "Honorarios de diseño No. de identificación: LAP-01 Objeto de impuesto: 02 - Sí objeto",
            "IVA 16 %: $197.53", "Retención de ISR 1.25 %: -$15.43", "Retención de IVA 10.6667 %: -$131.69", "$1,234.567891", "$1,234.57",
            "Libro Objeto de impuesto: 02 - Sí objeto IVA: Exento");
        Dice(
            texto,
            "TOTAL CON LETRA MIL TRESCIENTOS OCHENTA Y CUATRO PESOS 98/100 M.N.", "Subtotal $1,334.57", "IVA 16 % $197.53", "IVA Exento",
            "Retención de ISR -$15.43", "Retención de IVA -$131.69", "Total $1,384.98", "OBSERVACIONES Entregar en almacén");
        Dice(
            texto,
            "No. de serie del certificado del emisor: 30001000000500003416", "No. de serie del certificado del SAT: 00000000000000000000",
            "RFC del proveedor de certificación: AAA010101AAA", "Sello digital del CFDI: U0VMTE8gREVMIENTRA+/8=",
            "Sello digital del SAT: U0lNVUxBRE8=",
            $"Cadena original del complemento de certificación digital del SAT: {factura.Cfdi.Timbre.CadenaOriginal}");
        Dice(texto, PdfDeFactura.Leyenda, "Factura F12 · Página 1 de 1");
        Assert.DoesNotContain("Descuento", texto);
        Assert.DoesNotContain(Junto(PdfDeFactura.SinValidezFiscal), texto);
        Assert.Equal(("Factura F12", "ABC"), (pdf.Information.Title, pdf.Information.Author));
        Assert.Equal((612, 792), (pdf.GetPage(1).Width, pdf.GetPage(1).Height));
    }

    [Fact]
    public void RF_FAC_12_muestra_el_descuento_de_cada_partida_y_el_de_la_factura()
    {
        using var pdf = Abrir(Factura() with { Cfdi = CfdiImpreso.Leer(Crear.Timbrado(Crear.EmitidaConDescuentos())) });

        Dice(
            Texto(pdf),
            "Objeto de impuesto: 02 - Sí objeto Descuento: -$145.00 IVA 16 %: $136.80", "Descuento: -$5.00 IVA: Exento",
            "Subtotal $1,100.00 Descuento -$150.00 IVA 16 % $136.80", "Total $1,086.80");
    }

    [Fact]
    public void RF_FAC_13_los_textos_de_la_empresa_van_despues_de_las_observaciones_y_sin_titulo()
    {
        using var pdf = Abrir(Factura() with { Observaciones = "Entregar en almacén", Textos = "Paga a 30 días.\n\nGracias por tu compra." });

        Dice(Texto(pdf), "OBSERVACIONES Entregar en almacén Paga a 30 días. Gracias por tu compra. No. de serie");
    }

    [Theory]
    [InlineData("003", "IEPS")]
    [InlineData("009", "009")]
    public void Nombra_los_demas_impuestos(string clave, string nombre)
    {
        var factura = Factura();
        using var pdf = Abrir(factura with { Cfdi = factura.Cfdi with { Traslados = [new ImpuestoImpreso(clave, 0.08m, 80m)] } });

        Dice(Texto(pdf), $"{nombre} 8 % $80.00");
    }

    [Fact]
    public void Sin_observaciones_no_lleva_su_titulo_y_una_clave_sin_descripcion_va_sola()
    {
        using var pdf = Abrir(Factura() with { Descripciones = new DescripcionesDelSat(new Dictionary<(CatalogoSat, string), string>()) });

        Assert.DoesNotContain("OBSERVACIONES", Texto(pdf));
        Dice(Texto(pdf), "Uso del CFDI: G03 COMPROBANTE");
    }

    [Fact]
    public void Con_muchas_partidas_ocupa_varias_paginas_y_cada_una_dice_de_que_factura_es_y_que_no_vale()
    {
        var productos = Enumerable.Range(1, 80).Select(i => Crear.Producto($"Producto-{i:000}")).ToArray();
        using var pdf = Abrir(Factura(productos) with { SinValidez = true });

        Assert.True(pdf.NumberOfPages > 2);
        var texto = Texto(pdf);
        Assert.All(productos, p => Assert.Contains(p.Descripcion, texto));
        Assert.All(pdf.GetPages(), p =>
        {
            Dice(Junto(p.Text), "FACTURA F12", $"Página {p.Number} de {pdf.NumberOfPages}", PdfDeFactura.SinValidezFiscal);
            // En diagonal y dentro de la hoja.
            var marca = p.Letters.Where(l => l.PointSize > 50).ToList();
            Assert.Equal(TextOrientation.Other, marca[0].TextOrientation);
            Assert.All(marca, l => Assert.True(
                l.BoundingBox is { Left: > 0, Bottom: > 0 } r && r.Right < p.Width && r.Top < p.Height));
        });
        Dice(Junto(pdf.GetPage(2).Text), "Descripción", "Precio unitario");
    }

    [Fact]
    public void Una_descripcion_larguisima_o_con_un_emoji_no_impide_generarlo()
    {
        using var pdf = Abrir(Factura(Crear.Producto(new string('W', 998) + "😀")));

        Dice(Texto(pdf), new string('W', 998));
    }

    /// <summary>Las imágenes de la página, de izquierda a derecha.</summary>
    private static List<IPdfImage> Imagenes(PdfDocument pdf) => [.. pdf.GetPage(1).GetImages().OrderBy(i => i.BoundingBox.Bottom)];

    [Fact]
    public void El_QR_se_lee_y_lleva_a_la_verificacion_del_SAT()
    {
        var factura = Factura();
        using var pdf = Abrir(factura);

        var qr = Assert.Single(Imagenes(pdf));

        Assert.True(qr.TryGetPng(out var png));
        using var imagen = SKBitmap.Decode(png);
        Assert.Equal(factura.Cfdi.Verificacion, new ZXing.SkiaSharp.BarcodeReader().Decode(imagen).Text);
        // 2.75 cm son 78 puntos.
        Assert.True(qr.BoundingBox.Width >= 78 && qr.BoundingBox.Height >= 78);
    }

    [Fact]
    public void Lleva_el_logotipo_y_si_esta_danado_sale_sin_el()
    {
        using var dibujo = new SKBitmap(400, 100);
        dibujo.Erase(SKColors.Navy);
        using var datos = dibujo.Encode(SKEncodedImageFormat.Png, 90);

        using var con = Abrir(Factura() with { Logotipo = datos.ToArray() });
        using var danado = Abrir(Factura() with { Logotipo = [0x89, 0x50, 0x4E, 0x47] });

        var logotipo = Imagenes(con)[1].BoundingBox;
        Assert.Equal((100, 25), (Math.Round(logotipo.Width), Math.Round(logotipo.Height)));
        Assert.Single(Imagenes(danado));
    }
}
