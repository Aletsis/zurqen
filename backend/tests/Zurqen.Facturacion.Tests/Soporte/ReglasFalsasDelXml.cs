using System.Xml.Linq;
using Zurqen.Facturacion.Aplicacion.Cfdi;
using Zurqen.Facturacion.Infraestructura.Cfdi;

namespace Zurqen.Facturacion.Tests.Soporte;

/// <summary>Las reglas de verdad, a las que se les puede pedir que rechacen el XML.</summary>
internal sealed class ReglasFalsasDelXml : IReglasDelXml
{
    /// <summary>Leer los archivos del SAT tarda: las pruebas los comparten.</summary>
    private static readonly Lazy<ReglasDelXmlDelSat> DelSat = new(() => new ReglasDelXmlDelSat());

    public static ReglasDelXmlDelSat Reales => DelSat.Value;

    public IReadOnlyList<string>? Rechazo { get; set; }

    public string CadenaOriginal(XDocument cfdi) => Reales.CadenaOriginal(cfdi);

    public IReadOnlyList<string> Errores(XDocument cfdi) => Rechazo ?? Reales.Errores(cfdi);
}
