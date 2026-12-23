namespace Zurqen.Facturacion.Dominio.Bitacora;

/// <summary>Lo que Facturación escribe en la bitácora (RF-NUC-05). Se guardan así: no se renombran.</summary>
public static class AccionesDeFacturacion
{
    public const string EntidadFactura = "factura";

    public const string FacturaCreada = "factura.creada";
    public const string FacturaEditada = "factura.editada";
    public const string FacturaEliminada = "factura.eliminada";
    public const string FacturaEmitida = "factura.emitida";

    public const string EntidadCuentaDePac = "cuenta-de-pac";

    public const string PacConfigurado = "pac.configurado";
}
