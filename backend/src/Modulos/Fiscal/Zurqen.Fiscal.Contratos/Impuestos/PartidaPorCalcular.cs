namespace Zurqen.Fiscal.Contratos.Impuestos;

/// <summary>Un impuesto que se traslada o se retiene en una partida, con las claves del CFDI.</summary>
/// <param name="Impuesto">Su clave en <c>c_Impuesto</c>; ver <see cref="ClavesDeImpuestos"/>.</param>
/// <param name="Factor">Su clave en <c>c_TipoFactor</c>: Tasa o Exento.</param>
/// <param name="Tasa">0.16 es 16 %; null si es exento.</param>
public sealed record ImpuestoPorCalcular(string Impuesto, string Factor, decimal? Tasa);

/// <param name="Cantidad">Mayor que cero, con hasta seis decimales.</param>
/// <param name="ValorUnitario">En pesos, antes de impuestos; mayor que cero, con hasta seis decimales.</param>
/// <param name="ObjetoImp">Su clave en <c>c_ObjetoImp</c>, de 01 a 04. Solo 02 lleva impuestos, y al menos un traslado.</param>
/// <param name="Traslados">Uno por impuesto como máximo.</param>
/// <param name="Retenciones">
/// Una por impuesto como máximo. El motor calcula las que se le piden; cuáles tocan según el cliente lo decide quien llama,
/// con las reglas que confirme el despacho (RF-FIS-03).
/// </param>
/// <param name="Descuento">Solo el de esta partida; el del documento va aparte (RF-FAC-12).</param>
public sealed record PartidaPorCalcular(
    decimal Cantidad,
    decimal ValorUnitario,
    string ObjetoImp,
    IReadOnlyList<ImpuestoPorCalcular> Traslados,
    IReadOnlyList<ImpuestoPorCalcular> Retenciones,
    DescuentoPorCalcular? Descuento = null);
