namespace Zurqen.Fiscal.Contratos.Impuestos;

/// <summary>Las claves de los catálogos del SAT que el motor de cálculo distingue.</summary>
public static class ClavesDeImpuestos
{
    /// <summary>ISR en <c>c_Impuesto</c>: solo se retiene.</summary>
    public const string Isr = "001";

    /// <summary>IVA en <c>c_Impuesto</c>: se traslada y se retiene.</summary>
    public const string Iva = "002";

    /// <summary>En <c>c_TipoFactor</c>.</summary>
    public const string Tasa = "Tasa";

    /// <summary>En <c>c_TipoFactor</c>: solo para traslados, sin tasa ni importe.</summary>
    public const string Exento = "Exento";

    /// <summary>Sí objeto de impuesto, en <c>c_ObjetoImp</c>: el único que lleva impuestos desglosados.</summary>
    public const string ObjetoConImpuestos = "02";
}
