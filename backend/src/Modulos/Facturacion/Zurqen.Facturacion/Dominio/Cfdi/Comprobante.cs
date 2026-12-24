using Zurqen.Compartido.Dominio;

namespace Zurqen.Facturacion.Dominio.Cfdi;

/// <summary>
/// Lo que se manda al PAC de una factura (RF-FAC-02), byte por byte. Se guarda antes de llamarlo, para que cada reintento mande lo
/// mismo y no se timbre dos veces (S3, D2). No se cambia: al corregir la factura se genera otro.
/// </summary>
public sealed class Comprobante : EntidadDeEmpresa
{
    private Comprobante(Guid facturaId, int numero, string? numeroDeCertificado, byte[] xml, byte[]? solicitud)
    {
        FacturaId = facturaId;
        Numero = numero;
        NumeroDeCertificado = numeroDeCertificado;
        Xml = xml;
        Solicitud = solicitud;
    }

    public Guid FacturaId { get; private set; }

    /// <summary>El primero de la factura es el 1; el vigente es el de <c>Factura.Sellados</c>.</summary>
    public int Numero { get; private set; }

    /// <summary>El del CSD que lo selló; null si el sello lo pone el PAC.</summary>
    public string? NumeroDeCertificado { get; private set; }

    /// <summary>En UTF-8. Si el sello lo pone el PAC, no lo lleva: sirve para comparar lo que regrese.</summary>
    public byte[] Xml { get; private set; }

    /// <summary>Los datos que se le mandan a un PAC que sella; null si se le manda el XML.</summary>
    public byte[]? Solicitud { get; private set; }

    public static Comprobante Crear(Guid facturaId, int numero, string numeroDeCertificado, byte[] xml) =>
        new(facturaId, numero, numeroDeCertificado, xml, null);

    public static Comprobante SinSello(Guid facturaId, int numero, byte[] xml, byte[] solicitud) =>
        new(facturaId, numero, null, xml, solicitud);
}
