using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Contratos.Impuestos;

namespace Zurqen.Fiscal.Contratos.Cfdi;

/// <summary>
/// Las combinaciones de catálogos que exige el SAT en un CFDI de ingreso (RF-FIS-04), para avisar qué corregir antes de
/// timbrar en lugar de recibir el rechazo del PAC.
/// </summary>
public interface IReglasDelCfdi
{
    /// <summary>
    /// null si todo está vigente en la fecha del CFDI y se admite junto. Si no, todos los errores a la vez, cada uno en su
    /// campo: "emisor.regimenFiscal", "receptor.usoCfdi", "formaPago", "partidas.0.claveProdServ".
    /// </summary>
    Task<ErrorDeValidacion?> RevisarAsync(DatosDelCfdi datos, CancellationToken ct);
}

/// <param name="Fecha">La fecha local del CFDI: las claves se buscan vigentes ese día.</param>
/// <param name="MetodoPago">PUE o PPD.</param>
public sealed record DatosDelCfdi(
    DateOnly Fecha,
    EmisorDelCfdi Emisor,
    ReceptorDelCfdi Receptor,
    string MetodoPago,
    string FormaPago,
    IReadOnlyList<ClavesDePartida> Partidas);

/// <param name="CodigoPostal">El lugar de expedición: el de la sucursal que factura.</param>
public sealed record EmisorDelCfdi(Rfc Rfc, string RegimenFiscal, string CodigoPostal);

/// <param name="CodigoPostal">El de su domicilio fiscal.</param>
public sealed record ReceptorDelCfdi(Rfc Rfc, string RegimenFiscal, string CodigoPostal, string UsoCfdi);

public sealed record ClavesDePartida(
    string ClaveProdServ,
    string ClaveUnidad,
    string ObjetoImp,
    IReadOnlyList<ImpuestoPorCalcular> Traslados,
    IReadOnlyList<ImpuestoPorCalcular> Retenciones);
