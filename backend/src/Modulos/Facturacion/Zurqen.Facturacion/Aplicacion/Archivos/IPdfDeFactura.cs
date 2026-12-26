using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Facturacion.Dominio.Cfdi;

namespace Zurqen.Facturacion.Aplicacion.Archivos;

/// <summary>Las claves del SAT con su descripción, para quien lee la factura.</summary>
public sealed class DescripcionesDelSat(IReadOnlyDictionary<(CatalogoSat Catalogo, string Clave), string> descripciones)
{
    /// <summary>"601 - General de Ley Personas Morales", o solo la clave si ya no está en el catálogo.</summary>
    public string Con(CatalogoSat catalogo, string clave) =>
        descripciones.TryGetValue((catalogo, clave), out var descripcion) ? $"{clave} - {descripcion}" : clave;
}

/// <param name="Observaciones">Las de la factura: el CFDI no las lleva.</param>
/// <param name="Logotipo">El que tenía la empresa al emitir; null si no tenía.</param>
/// <param name="SinValidez">Se timbró en el ambiente de pruebas.</param>
/// <param name="Textos">Los de la empresa al emitir (RF-FAC-13); null si no lleva.</param>
public sealed record FacturaPorImprimir(
    CfdiImpreso Cfdi, DescripcionesDelSat Descripciones, string? Observaciones, byte[]? Logotipo, bool SinValidez,
    string? Textos = null);

/// <summary>La representación impresa de un CFDI (RF-FAC-06).</summary>
public interface IPdfDeFactura
{
    byte[] Generar(FacturaPorImprimir factura);
}
