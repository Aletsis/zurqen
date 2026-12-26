namespace Zurqen.Facturacion.Dominio.Bitacora;

/// <summary>Lo que Facturación escribe en la bitácora (RF-NUC-05). Se guardan así: no se renombran.</summary>
public static class AccionesDeFacturacion
{
    public const string EntidadFactura = "factura";

    public const string FacturaCreada = "factura.creada";
    public const string FacturaEditada = "factura.editada";
    public const string FacturaEliminada = "factura.eliminada";
    public const string FacturaEmitida = "factura.emitida";
    public const string FacturaTimbrada = "factura.timbrada";
    public const string FacturaRechazada = "factura.rechazada";
    public const string FacturaVencida = "factura.vencida";
    public const string FacturaSinTimbre = "factura.sin-timbre";
    public const string FacturaReintentada = "factura.reintentada";
    public const string FacturaDescartada = "factura.descartada";

    public const string EntidadCuentaDePac = "cuenta-de-pac";

    public const string PacConfigurado = "pac.configurado";
    public const string PacDetenido = "pac.detenido";
    public const string PacReanudado = "pac.reanudado";
    public const string CredencialesOlvidadas = "pac.credenciales-borradas";

    public const string EntidadTextosDelPdf = "textos-del-pdf";

    public const string TextosCambiados = "textos-del-pdf.cambiados";
}
