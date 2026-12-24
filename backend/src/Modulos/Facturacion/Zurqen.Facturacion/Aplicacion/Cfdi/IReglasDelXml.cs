using System.Xml.Linq;

namespace Zurqen.Facturacion.Aplicacion.Cfdi;

/// <summary>Lo que el SAT define sobre el XML de un CFDI 4.0 (RF-FAC-02).</summary>
public interface IReglasDelXml
{
    /// <summary>El texto que se firma: los datos del CFDI en el orden del SAT, separados con |.</summary>
    string CadenaOriginal(XDocument cfdi);

    /// <summary>Lo que no cumple con el XSD del SAT; vacía si todo está bien.</summary>
    IReadOnlyList<string> Errores(XDocument cfdi);
}
