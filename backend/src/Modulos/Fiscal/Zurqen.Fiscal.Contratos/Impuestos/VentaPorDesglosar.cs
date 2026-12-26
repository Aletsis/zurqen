namespace Zurqen.Fiscal.Contratos.Impuestos;

/// <summary>Una venta de la que se conoce lo que pagó el cliente, como en un ticket (RF-FAC-14).</summary>
/// <param name="Total">En pesos, con su impuesto incluido; mayor que cero, con hasta dos decimales.</param>
/// <param name="Traslado">El IVA que ya incluye.</param>
public sealed record VentaPorDesglosar(decimal Total, ImpuestoPorCalcular Traslado);
