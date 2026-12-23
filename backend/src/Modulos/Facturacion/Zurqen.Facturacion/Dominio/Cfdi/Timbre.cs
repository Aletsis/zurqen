using Zurqen.Compartido.Dominio;

namespace Zurqen.Facturacion.Dominio.Cfdi;

/// <summary>
/// El timbre de una factura y el CFDI completo (RF-FAC-03): el documento legal, que no se cambia ni se borra. Que exista es lo que
/// hace a la factura Timbrada: se guardan en la misma transacción.
/// </summary>
public sealed class Timbre : EntidadDeEmpresa
{
    /// <summary>Para EF Core.</summary>
    private Timbre()
    {
        RfcDelPac = SelloDelSat = NumeroDeCertificadoDelSat = string.Empty;
        Xml = [];
    }

    public Guid FacturaId { get; private set; }

    /// <summary>El XML sellado que se timbró: una factura corregida tiene varios.</summary>
    public Guid ComprobanteId { get; private set; }

    /// <summary>El folio fiscal.</summary>
    public Guid Uuid { get; private set; }

    /// <summary>La hora del centro de México, sin zona, como va en el timbre.</summary>
    public DateTime Fecha { get; private set; }

    public string RfcDelPac { get; private set; }

    public string SelloDelSat { get; private set; }

    public string NumeroDeCertificadoDelSat { get; private set; }

    /// <summary>En UTF-8, byte por byte como lo regresó el PAC.</summary>
    public byte[] Xml { get; private set; }

    public static Timbre Crear(Guid facturaId, Guid comprobanteId, TimbreFiscal t) =>
        new()
        {
            FacturaId = facturaId,
            ComprobanteId = comprobanteId,
            Uuid = t.Uuid,
            Fecha = t.Fecha,
            RfcDelPac = t.RfcDelPac,
            SelloDelSat = t.SelloDelSat,
            NumeroDeCertificadoDelSat = t.NumeroDeCertificadoDelSat,
            Xml = t.Xml,
        };
}
