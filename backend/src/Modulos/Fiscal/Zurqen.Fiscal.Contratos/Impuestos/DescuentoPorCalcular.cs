namespace Zurqen.Fiscal.Contratos.Impuestos;

/// <summary>Se guarda y viaja por nombre: no se renombra.</summary>
public enum TipoDeDescuento
{
    Porcentaje,

    /// <summary>En pesos.</summary>
    Importe,
}

/// <summary>Un descuento como se captura, de una partida o de todo el documento (RF-FAC-12).</summary>
/// <param name="Valor">10 es 10 % o $10.00, según el tipo.</param>
public sealed record DescuentoPorCalcular(TipoDeDescuento Tipo, decimal Valor);
