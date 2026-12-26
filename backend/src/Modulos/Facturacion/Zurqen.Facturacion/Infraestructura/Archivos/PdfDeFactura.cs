using System.Globalization;
using Microsoft.Extensions.Logging;
using QRCoder;
using QuestPDF;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Facturacion.Aplicacion.Archivos;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;

namespace Zurqen.Facturacion.Infraestructura.Archivos;

/// <summary>El PDF con QuestPDF (S3, D11), en tamaño carta y con la letra que trae la biblioteca: igual en cualquier servidor.</summary>
public sealed partial class PdfDeFactura(ILogger<PdfDeFactura> registro) : IPdfDeFactura
{
    public const string SinValidezFiscal = "SIN VALIDEZ FISCAL";

    public const string Leyenda = "Este documento es una representación impresa de un CFDI";

    private const string Meses = "enero febrero marzo abril mayo junio julio agosto septiembre octubre noviembre diciembre";
    private const string Gris = "#5F6368";
    private const string Linea = "#D0D5DD";
    private const string Fondo = "#F2F4F7";
    private const string RojoTransparente = "#38C62828";

    static PdfDeFactura()
    {
        // Gratis mientras la empresa que lo usa facture menos de un millón de dólares al año (S3, D11).
        Settings.License = LicenseType.Community;
        // Un carácter que la letra no tiene, como un emoji en una descripción, no debe dejar a la factura sin PDF.
        Settings.ThrowOnMissingTextGlyphs = false;
    }

    public byte[] Generar(FacturaPorImprimir factura)
    {
        var logotipo = Abrir(factura.Logotipo);
        return Document.Create(documento => documento.Page(pagina =>
        {
            pagina.Size(PageSizes.Letter);
            pagina.Margin(1.2f, Unit.Centimetre);
            pagina.DefaultTextStyle(t => t.FontSize(8));
            pagina.Header().PaddingBottom(8).Element(c => Encabezado(c, factura, logotipo));
            pagina.Content().Element(c => Contenido(c, factura));
            pagina.Footer().PaddingTop(6).Element(c => Pie(c, factura.Cfdi));
            if (factura.SinValidez)
            {
                pagina.Foreground().Element(Marca);
            }
        }))
        .WithMetadata(new DocumentMetadata
        {
            Title = $"Factura {factura.Cfdi.Folio}",
            Author = factura.Cfdi.Emisor.Nombre,
            Language = "es-MX",
        })
        .GeneratePdf();
    }

    /// <summary>Al subirlo solo se revisa cómo empieza: uno dañado se omite, porque la factura vale igual sin él.</summary>
    private Image? Abrir(byte[]? logotipo)
    {
        if (logotipo is null)
        {
            return null;
        }

        try
        {
            return Image.FromBinaryData(logotipo);
        }
        catch (Exception e)
        {
            LogotipoIlegible(registro, e);
            return null;
        }
    }

    private static void Encabezado(IContainer lugar, FacturaPorImprimir factura, Image? logotipo)
    {
        var (cfdi, sat) = (factura.Cfdi, factura.Descripciones);
        lugar.Row(fila =>
        {
            fila.Spacing(12);
            if (logotipo is not null)
            {
                fila.ConstantItem(100).MaxHeight(60).Image(logotipo).FitArea();
            }

            fila.RelativeItem().Column(emisor =>
            {
                emisor.Item().Text(cfdi.Emisor.Nombre).FontSize(12).Bold();
                Dato(emisor, "RFC", cfdi.Emisor.Rfc);
                Dato(emisor, "Régimen fiscal", sat.Con(CatalogoSat.RegimenFiscal, cfdi.Emisor.RegimenFiscal));
                Dato(emisor, "Lugar de expedición", cfdi.LugarDeExpedicion);
            });
            fila.ConstantItem(225).Column(folio =>
            {
                folio.Item().Text($"FACTURA {cfdi.Folio}").FontSize(12).Bold();
                Dato(folio, "Folio fiscal", cfdi.Timbre.Uuid);
                Dato(folio, "Emisión", Fecha(cfdi.Fecha));
                Dato(folio, "Certificación", Fecha(cfdi.Timbre.Fecha));
            });
        });
    }

    private static void Contenido(IContainer lugar, FacturaPorImprimir factura)
    {
        var (cfdi, sat) = (factura.Cfdi, factura.Descripciones);
        lugar.Column(columna =>
        {
            columna.Spacing(8);
            columna.Item().Background(Fondo).Padding(6).Row(fila =>
            {
                fila.Spacing(12);
                fila.RelativeItem().Column(c =>
                {
                    c.Item().Text("CLIENTE").FontColor(Gris).Bold();
                    c.Item().Text(cfdi.Receptor.Nombre).FontSize(10).Bold();
                    Dato(c, "RFC", cfdi.Receptor.Rfc);
                    Dato(c, "Régimen fiscal", sat.Con(CatalogoSat.RegimenFiscal, cfdi.Receptor.RegimenFiscal));
                    Dato(c, "Código postal", cfdi.Receptor.CodigoPostal!);
                    Dato(c, "Uso del CFDI", sat.Con(CatalogoSat.UsoCfdi, cfdi.UsoCfdi));
                });
                fila.RelativeItem().Column(c =>
                {
                    c.Item().Text("COMPROBANTE").FontColor(Gris).Bold();
                    Dato(c, "Tipo", sat.Con(CatalogoSat.TipoDeComprobante, cfdi.TipoDeComprobante));
                    if (cfdi.Global is { } periodo)
                    {
                        Dato(c, "Factura global", Periodo(periodo));
                    }

                    Dato(c, "Método de pago", sat.Con(CatalogoSat.MetodoPago, cfdi.MetodoPago));
                    Dato(c, "Forma de pago", sat.Con(CatalogoSat.FormaPago, cfdi.FormaPago));
                    Dato(c, "Moneda", sat.Con(CatalogoSat.Moneda, cfdi.Moneda));
                    Dato(c, "Exportación", sat.Con(CatalogoSat.Exportacion, cfdi.Exportacion));
                });
            });
            columna.Item().Element(c => Partidas(c, cfdi, sat));
            columna.Item().ShowEntire().Element(c => Totales(c, cfdi));
            if (factura.Observaciones is { } observaciones)
            {
                columna.Item().Column(c =>
                {
                    c.Item().Text("OBSERVACIONES").FontColor(Gris).Bold();
                    c.Item().Text(observaciones);
                });
            }

            if (factura.Textos is { } textos)
            {
                columna.Item().Text(textos);
            }

            columna.Item().ShowEntire().Element(c => Sellos(c, cfdi));
        });
    }

    private static void Partidas(IContainer lugar, CfdiImpreso cfdi, DescripcionesDelSat sat) => lugar.Table(tabla =>
    {
        tabla.ColumnsDefinition(c =>
        {
            c.ConstantColumn(50);
            c.ConstantColumn(48);
            c.ConstantColumn(62);
            c.RelativeColumn();
            c.ConstantColumn(74);
            c.ConstantColumn(74);
        });
        tabla.Header(e =>
        {
            foreach (var titulo in (string[])["Clave", "Cantidad", "Unidad", "Descripción"])
            {
                e.Cell().Background(Fondo).Padding(4).Text(titulo).Bold();
            }

            foreach (var titulo in (string[])["Precio unitario", "Importe"])
            {
                e.Cell().Background(Fondo).Padding(4).AlignRight().Text(titulo).Bold();
            }
        });
        foreach (var p in cfdi.Conceptos)
        {
            Celda().Text(p.ClaveProdServ);
            Celda().Text(p.Cantidad.ToString("#,##0.######", CultureInfo.InvariantCulture));
            Celda().Text(sat.Con(CatalogoSat.ClaveUnidad, p.ClaveUnidad));
            Celda().PreventPageBreak().Column(c =>
            {
                c.Item().Text(p.Descripcion);
                if (p.NumeroIdentificacion is { } numero)
                {
                    Dato(c, "No. de identificación", numero);
                }

                Dato(c, "Objeto de impuesto", sat.Con(CatalogoSat.ObjetoImp, p.ObjetoImp));
                if (p.Descuento > 0m)
                {
                    Dato(c, "Descuento", $"-{Pesos(p.Descuento)}");
                }

                foreach (var (nombre, importe) in Impuestos(p.Traslados, p.Retenciones))
                {
                    Dato(c, nombre, importe);
                }
            });
            Celda().AlignRight().Text(Pesos(p.ValorUnitario));
            Celda().AlignRight().Text(Pesos(p.Importe));
        }

        IContainer Celda() => tabla.Cell().BorderBottom(0.5f).BorderColor(Linea).Padding(4);
    });

    private static void Totales(IContainer lugar, CfdiImpreso cfdi) => lugar.Row(fila =>
    {
        fila.Spacing(12);
        fila.RelativeItem().Column(c =>
        {
            c.Item().Text("TOTAL CON LETRA").FontColor(Gris).Bold();
            c.Item().Text(ImporteConLetra.EnPesos(cfdi.Total));
        });
        fila.ConstantItem(220).Column(c =>
        {
            Renglon(c, "Subtotal", Pesos(cfdi.Subtotal));
            if (cfdi.Descuento > 0m)
            {
                Renglon(c, "Descuento", $"-{Pesos(cfdi.Descuento)}");
            }

            foreach (var (nombre, importe) in Impuestos(cfdi.Traslados, cfdi.Retenciones))
            {
                Renglon(c, nombre, importe);
            }

            c.Item().PaddingTop(3).BorderTop(1).PaddingTop(3).DefaultTextStyle(t => t.FontSize(11).Bold())
                .Column(total => Renglon(total, "Total", Pesos(cfdi.Total)));
        });
    });

    private static void Renglon(ColumnDescriptor columna, string nombre, string importe) => columna.Item().Row(fila =>
    {
        fila.RelativeItem().Text(nombre);
        fila.AutoItem().Text(importe);
    });

    private static void Sellos(IContainer lugar, CfdiImpreso cfdi) => lugar.Row(fila =>
    {
        fila.Spacing(10);
        // Al menos 2.75 cm por lado, según terceros; falta verlo en una fuente del SAT (S3, Por comprobar).
        fila.ConstantItem(3.5f, Unit.Centimetre).Image(CodigoQr(cfdi.Verificacion)).UseOriginalImage();
        fila.RelativeItem().DefaultTextStyle(t => t.FontSize(6)).Column(c =>
        {
            c.Spacing(3);
            Dato(c, "No. de serie del certificado del emisor", cfdi.NumeroDeCertificado);
            Dato(c, "No. de serie del certificado del SAT", cfdi.Timbre.NumeroDeCertificadoDelSat);
            Dato(c, "RFC del proveedor de certificación", cfdi.Timbre.RfcDelPac);
            Dato(c, "Sello digital del CFDI", cfdi.Sello);
            Dato(c, "Sello digital del SAT", cfdi.Timbre.SelloDelSat);
            Dato(c, "Cadena original del complemento de certificación digital del SAT", cfdi.Timbre.CadenaOriginal);
        });
    });

    private static void Pie(IContainer lugar, CfdiImpreso cfdi) =>
        lugar.DefaultTextStyle(t => t.FontSize(7).FontColor(Gris)).Row(fila =>
        {
            fila.RelativeItem().Text(Leyenda);
            fila.AutoItem().Text(t =>
            {
                t.Span($"Factura {cfdi.Folio} · Página ");
                t.CurrentPageNumber();
                t.Span(" de ");
                t.TotalPages();
            });
        });

    /// <summary>En diagonal, centrada en la hoja y encima de todo, en cada página.</summary>
    private static void Marca(IContainer lugar) => lugar
        .AlignCenter()
        .AlignMiddle()
        .Rotate(-50)
        .Text(SinValidezFiscal).FontSize(56).Bold().FontColor(RojoTransparente);

    private static void Dato(ColumnDescriptor columna, string nombre, string valor) => columna.Item().Text(t =>
    {
        t.Span($"{nombre}: ").FontColor(Gris);
        t.Span(valor);
    });

    private static IEnumerable<(string Nombre, string Importe)> Impuestos(
        IEnumerable<ImpuestoImpreso> traslados, IEnumerable<ImpuestoImpreso> retenciones) =>
    [
        .. traslados.Select(t => t.Importe is { } importe
            ? ($"{Impuesto(t)}{Tasa(t)}", Pesos(importe))
            : (Impuesto(t), "Exento")),
        .. retenciones.Select(r => ($"Retención de {Impuesto(r)}{Tasa(r)}", $"-{Pesos(r.Importe!.Value)}")),
    ];

    private static string Impuesto(ImpuestoImpreso i) => i.Impuesto switch
    {
        "001" => "ISR",
        "002" => "IVA",
        "003" => "IEPS",
        _ => i.Impuesto,
    };

    private static string Tasa(ImpuestoImpreso i) =>
        i.Tasa is { } tasa ? $" {(tasa * 100).ToString("0.####", CultureInfo.InvariantCulture)} %" : "";

    /// <summary>Con los decimales que lleve el CFDI, y al menos dos.</summary>
    private static string Pesos(decimal monto) => monto.ToString("$#,##0.00####", CultureInfo.InvariantCulture);

    /// <summary>"Mensual, diciembre de 2026".</summary>
    private static string Periodo(PeriodoGlobal periodo) =>
        $"{periodo.Periodicidad}, {Meses.Split(' ')[periodo.Mes - 1]} de {periodo.Anio}";

    private static string Fecha(DateTime fecha) => fecha.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture);

    private static byte[] CodigoQr(string direccion)
    {
        using var generador = new QRCodeGenerator();
        using var datos = generador.CreateQrCode(direccion, QRCodeGenerator.ECCLevel.M);
        using var imagen = new PngByteQRCode(datos);
        return imagen.GetGraphic(10);
    }

    [LoggerMessage(LogLevel.Warning, "No se pudo leer el logotipo guardado con la factura; el PDF sale sin él.")]
    private static partial void LogotipoIlegible(ILogger registro, Exception causa);
}
