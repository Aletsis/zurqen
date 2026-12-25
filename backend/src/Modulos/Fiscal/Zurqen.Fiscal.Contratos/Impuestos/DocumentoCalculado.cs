namespace Zurqen.Fiscal.Contratos.Impuestos;

/// <summary>Un impuesto ya calculado, de una partida o del resumen del documento. Los importes van en centavos exactos.</summary>
/// <param name="Tasa">null si es exento.</param>
/// <param name="Importe">null si es exento: el CFDI no lo lleva.</param>
public sealed record ImpuestoCalculado(string Impuesto, string Factor, decimal? Tasa, decimal Base, decimal? Importe);

/// <param name="Importe">Cantidad por valor unitario, antes de descuentos.</param>
/// <param name="Descuento">El suyo más lo que le toca del descuento del documento; los impuestos van sobre lo que queda.</param>
public sealed record PartidaCalculada(
    decimal Importe,
    IReadOnlyList<ImpuestoCalculado> Traslados,
    IReadOnlyList<ImpuestoCalculado> Retenciones,
    decimal Descuento = 0m);

/// <summary>Lo retenido de un impuesto en todo el documento: el CFDI lo resume sin separar por tasa.</summary>
public sealed record RetencionDelDocumento(string Impuesto, decimal Importe);

/// <summary>Los importes de una cotización o de un CFDI, listos para guardarse e imprimirse.</summary>
/// <param name="Partidas">En el mismo orden en que se pidieron.</param>
/// <param name="Traslados">
/// Uno por impuesto, factor y tasa, en el orden en que aparecen. Si todos son exentos, el CFDI no lleva el total trasladado.
/// </param>
/// <param name="Retenciones">Una por impuesto.</param>
/// <param name="Total">Subtotal menos descuentos, más lo trasladado, menos lo retenido.</param>
/// <param name="Descuento">La suma de los descuentos de las partidas.</param>
public sealed record DocumentoCalculado(
    IReadOnlyList<PartidaCalculada> Partidas,
    decimal Subtotal,
    IReadOnlyList<ImpuestoCalculado> Traslados,
    IReadOnlyList<RetencionDelDocumento> Retenciones,
    decimal TotalTrasladado,
    decimal TotalRetenido,
    decimal Total,
    decimal Descuento = 0m);
