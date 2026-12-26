using Zurqen.Compartido.Dominio;

namespace Zurqen.Fiscal.Contratos.Impuestos;

/// <summary>
/// El único motor de cálculo de impuestos (RF-FIS-02, RNF-EXA-01): la cotización y el CFDI obtienen de aquí sus importes, así
/// que un mismo documento da siempre los mismos centavos.
/// </summary>
public interface ICalculadoraDeImpuestos
{
    /// <summary>
    /// Redondea a centavos el importe y cada impuesto de cada partida (la mitad, hacia arriba), y los totales son la suma de
    /// lo ya redondeado: lo que se imprime siempre suma. Los errores van en el campo de su partida, "partidas.0.cantidad".
    /// Que las tasas existan en el catálogo del SAT lo revisa <c>IReglasDelCfdi</c>.
    /// </summary>
    /// <param name="descuento">
    /// Sobre el total, después del de cada partida (RF-FAC-12). Se reparte entre las partidas en proporción a su importe, porque el
    /// CFDI lo lleva en cada concepto, y lo repartido suma exactamente el descuento. Sus errores van en "descuento".
    /// </param>
    Resultado<DocumentoCalculado> Calcular(IReadOnlyList<PartidaPorCalcular> partidas, DescuentoPorCalcular? descuento = null);

    /// <summary>
    /// Separa el impuesto de ventas que ya lo incluyen (RF-FAC-14). La base se redondea a centavos y el impuesto es lo que falta para
    /// el total: así cada venta suma exactamente lo que se cobró. Los errores van en el campo de su venta, "ventas.0.total".
    /// </summary>
    Resultado<DocumentoCalculado> Desglosar(IReadOnlyList<VentaPorDesglosar> ventas);
}
