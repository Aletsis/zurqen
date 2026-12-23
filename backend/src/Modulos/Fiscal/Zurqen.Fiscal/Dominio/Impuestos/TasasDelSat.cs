using System.Globalization;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Fiscal.Contratos.Impuestos;

namespace Zurqen.Fiscal.Dominio.Impuestos;

/// <summary>
/// Las filas vigentes de <c>c_TasaOCuota</c>. Los traslados tienen tasas fijas; las retenciones de ISR y de IVA, un rango.
/// </summary>
public sealed class TasasDelSat(IReadOnlyList<ClaveSat> filas)
{
    /// <summary>Lo exento no tiene tasa y siempre se admite.</summary>
    public bool AdmiteTraslado(ImpuestoPorCalcular impuesto) => Admite(impuesto, "traslado");

    public bool AdmiteRetencion(ImpuestoPorCalcular impuesto) => Admite(impuesto, "retencion");

    private bool Admite(ImpuestoPorCalcular impuesto, string uso) =>
        impuesto.Tasa is not { } tasa
        || filas.Any(f =>
            f.Atributos.GetValueOrDefault(uso) == "true"
            && f.Atributos.GetValueOrDefault("factor") == impuesto.Factor
            && EsDe(f, impuesto.Impuesto)
            && tasa <= Valor(f, "maximo")
            // Una tasa fija no tiene mínimo: solo se admite la suya.
            && tasa >= (Valor(f, "minimo") ?? Valor(f, "maximo")));

    /// <summary>Este catálogo lleva el nombre y no la clave; el SAT publica el 8 % como "IVA Crédito aplicado del 50%".</summary>
    private static bool EsDe(ClaveSat fila, string impuesto)
    {
        var nombre = fila.Atributos.GetValueOrDefault("impuesto", string.Empty).Split(' ')[0];
        return impuesto switch
        {
            ClavesDeImpuestos.Isr => nombre == "ISR",
            ClavesDeImpuestos.Iva => nombre == "IVA",
            _ => false,
        };
    }

    private static decimal? Valor(ClaveSat fila, string atributo) =>
        fila.Atributos.TryGetValue(atributo, out var texto) ? decimal.Parse(texto, CultureInfo.InvariantCulture) : null;
}
