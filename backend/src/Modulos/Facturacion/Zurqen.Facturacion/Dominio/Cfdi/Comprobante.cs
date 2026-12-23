using Zurqen.Compartido.Dominio;

namespace Zurqen.Facturacion.Dominio.Cfdi;

/// <summary>
/// El XML sellado de una factura (RF-FAC-02), byte por byte como se manda al PAC. Se guarda antes de llamarlo, para que cada
/// reintento mande el mismo y no se timbre dos veces (S3, D2). No se cambia: al corregir la factura se sella otro.
/// </summary>
public sealed class Comprobante : EntidadDeEmpresa
{
    private Comprobante(Guid facturaId, int numero, string numeroDeCertificado, byte[] xml)
    {
        FacturaId = facturaId;
        Numero = numero;
        NumeroDeCertificado = numeroDeCertificado;
        Xml = xml;
    }

    public Guid FacturaId { get; private set; }

    /// <summary>El primero de la factura es el 1; el vigente es el de <c>Factura.Sellados</c>.</summary>
    public int Numero { get; private set; }

    /// <summary>El del CSD que lo selló.</summary>
    public string NumeroDeCertificado { get; private set; }

    /// <summary>En UTF-8.</summary>
    public byte[] Xml { get; private set; }

    public static Comprobante Crear(Guid facturaId, int numero, string numeroDeCertificado, byte[] xml) =>
        new(facturaId, numero, numeroDeCertificado, xml);
}
