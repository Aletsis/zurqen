using System.Text;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Dominio;

/// <summary>RF-FAC-06: lo que se imprime sale del XML timbrado.</summary>
public sealed class CfdiImpresoTests
{
    [Fact]
    public void Lee_todo_lo_que_se_imprime()
    {
        var cfdi = CfdiImpreso.Leer(Crear.Timbrado(Crear.Emitida(
            null,
            Crear.Producto("Honorarios", 1234.567891m, Crear.Iva16, Crear.RetencionDeIsr, Crear.RetencionDeIva),
            Crear.Producto("Libro", 100m, Crear.IvaExento) with { NumeroIdentificacion = null })));

        Assert.Equal(("F12", new DateTime(2026, 12, 31, 23, 5, 9), "22000"), (cfdi.Folio, cfdi.Fecha, cfdi.LugarDeExpedicion));
        Assert.Equal(("MXN", "03", "PUE", "G03"), (cfdi.Moneda, cfdi.FormaPago, cfdi.MetodoPago, cfdi.UsoCfdi));
        Assert.Equal(("I", "01"), (cfdi.TipoDeComprobante, cfdi.Exportacion));
        Assert.Equal((1334.57m, 0m, 1384.98m), (cfdi.Subtotal, cfdi.Descuento, cfdi.Total));
        Assert.All(cfdi.Conceptos, c => Assert.Equal(0m, c.Descuento));
        Assert.Equal(("30001000000500003416", "U0VMTE8gREVMIENTRA+/8="), (cfdi.NumeroDeCertificado, cfdi.Sello));
        Assert.Equal(new ParteImpresa("ABC010101AB1", "ABC", "601", null), cfdi.Emisor);
        Assert.Equal(new ParteImpresa("XYZ010101AB1", "ACEROS DEL NORTE", "601", "64000"), cfdi.Receptor);

        Assert.Equal(2, cfdi.Conceptos.Count);
        var (uno, dos) = (cfdi.Conceptos[0], cfdi.Conceptos[1]);
        Assert.Equal(
            ("43211503", "LAP-01", 1m, "H87", "Honorarios"),
            (uno.ClaveProdServ, uno.NumeroIdentificacion, uno.Cantidad, uno.ClaveUnidad, uno.Descripcion));
        Assert.Equal((1234.567891m, 1234.57m, "02"), (uno.ValorUnitario, uno.Importe, uno.ObjetoImp));
        Assert.Equal([new ImpuestoImpreso("002", 0.16m, 197.53m)], uno.Traslados);
        Assert.Equal(
            [new ImpuestoImpreso("001", 0.0125m, 15.43m), new ImpuestoImpreso("002", 0.106667m, 131.69m)], uno.Retenciones);
        Assert.Null(dos.NumeroIdentificacion);
        Assert.Equal([new ImpuestoImpreso("002", null, null)], dos.Traslados);
        Assert.Empty(dos.Retenciones);

        Assert.Equal(
            [new ImpuestoImpreso("002", 0.16m, 197.53m), new ImpuestoImpreso("002", null, null)],
            cfdi.Traslados.OrderByDescending(t => t.Tasa));
        Assert.Equal(
            [new ImpuestoImpreso("001", null, 15.43m), new ImpuestoImpreso("002", null, 131.69m)], cfdi.Retenciones);
    }

    [Fact]
    public void RF_FAC_12_lee_los_descuentos()
    {
        var cfdi = CfdiImpreso.Leer(Crear.Timbrado(Crear.EmitidaConDescuentos()));

        Assert.Equal((1100m, 150m, 1086.80m), (cfdi.Subtotal, cfdi.Descuento, cfdi.Total));
        Assert.Equal([145m, 5m], cfdi.Conceptos.Select(c => c.Descuento));
    }

    [Fact]
    public void El_timbre_lleva_su_cadena_original()
    {
        var timbre = CfdiImpreso.Leer(Crear.Timbrado(Crear.Emitida())).Timbre;

        Assert.Equal(
            (new DateTime(2027, 1, 5, 10, 0, 0), "AAA010101AAA", "U0lNVUxBRE8=", "00000000000000000000"),
            (timbre.Fecha, timbre.RfcDelPac, timbre.SelloDelSat, timbre.NumeroDeCertificadoDelSat));
        Assert.Equal(
            $"||1.1|{timbre.Uuid}|2027-01-05T10:00:00|AAA010101AAA|U0VMTE8gREVMIENTRA+/8=|00000000000000000000||",
            timbre.CadenaOriginal);
    }

    [Fact]
    public void Si_el_timbre_trae_leyenda_va_en_la_cadena()
    {
        var xml = Encoding.UTF8.GetString(Crear.Timbrado(Crear.Emitida())).Replace("SelloCFD=", "Leyenda=\"Aviso\" SelloCFD=");

        Assert.Contains("|AAA010101AAA|Aviso|U0V", CfdiImpreso.Leer(Encoding.UTF8.GetBytes(xml)).Timbre.CadenaOriginal);
    }

    [Fact]
    public void La_direccion_del_QR_protege_los_caracteres_especiales()
    {
        var emisor = Crear.Emisor with { Rfc = Zurqen.Compartido.Dominio.Rfc.Crear("Ñ&A010101AB1").Valor };

        var cfdi = CfdiImpreso.Leer(Crear.Timbrado(Crear.Emitida(), emisor));

        Assert.Equal(
            $"https://verificacfdi.facturaelectronica.sat.gob.mx/default.aspx?id={cfdi.Timbre.Uuid}"
            + "&re=%C3%91%26A010101AB1&rr=XYZ010101AB1&tt=1160.00&fe=NTRA%2B%2F8%3D",
            cfdi.Verificacion);
    }

    [Theory]
    [InlineData("c:Emisor", "c:Otro", "Falta Emisor en el CFDI.")]
    [InlineData(" UsoCFDI=", " Otro=", "Falta UsoCFDI en Receptor.")]
    public void Un_XML_al_que_le_falta_algo_lo_dice(string que, string por, string mensaje)
    {
        var xml = Encoding.UTF8.GetString(Crear.Timbrado(Crear.Emitida())).Replace(que.Replace("c:", "cfdi:"), por.Replace("c:", "cfdi:"));

        Assert.Equal(mensaje, Assert.Throws<FormatException>(() => CfdiImpreso.Leer(Encoding.UTF8.GetBytes(xml))).Message);
    }
}
