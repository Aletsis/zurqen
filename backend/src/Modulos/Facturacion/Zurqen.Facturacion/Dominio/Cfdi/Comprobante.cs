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

    /// <summary>
    /// La clave en <c>IAlmacenArchivos</c> del logotipo que lleva su PDF: el que tenía la empresa al emitir. null si no tenía.
    /// </summary>
    public string? Logotipo { get; private set; }

    /// <summary>Si la empresa mostraba las observaciones al emitir (RF-FAC-13).</summary>
    public bool ConObservaciones { get; private set; } = true;

    /// <summary>Los textos de la empresa que lleva su PDF, como estaban al emitir; null si ninguno.</summary>
    public string? Textos { get; private set; }

    public static Comprobante Crear(
        Guid facturaId, int numero, string numeroDeCertificado, byte[] xml, ImpresionDelComprobante? impresion = null) =>
        new Comprobante(facturaId, numero, numeroDeCertificado, xml, null).Con(impresion);

    public static Comprobante SinSello(
        Guid facturaId, int numero, byte[] xml, byte[] solicitud, ImpresionDelComprobante? impresion = null) =>
        new Comprobante(facturaId, numero, null, xml, solicitud).Con(impresion);

    private Comprobante Con(ImpresionDelComprobante? impresion)
    {
        if (impresion is not null)
        {
            (Logotipo, ConObservaciones, Textos) = (impresion.Logotipo, impresion.ConObservaciones, impresion.Textos);
        }

        return this;
    }
}

/// <summary>Lo que lleva el PDF y no está en el CFDI: se copia al emitir, para que después no cambie.</summary>
public sealed record ImpresionDelComprobante(string? Logotipo, bool ConObservaciones = true, string? Textos = null);
