using System.Globalization;
using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Comercial.Dominio.Productos;

/// <summary>El IVA que se propone trasladar al vender un producto. Se guarda y viaja por nombre: no se renombra.</summary>
public enum IvaPorDefecto
{
    Tasa16,

    /// <summary>El de la región fronteriza.</summary>
    Tasa8,

    Tasa0,

    Exento,
}

public static class ReglasDeIva
{
    /// <summary>El IVA en <c>c_Impuesto</c>.</summary>
    public const string Impuesto = "002";

    /// <summary>0.16 es 16 %; null si es exento.</summary>
    public static decimal? Tasa(this IvaPorDefecto iva) =>
        iva switch
        {
            IvaPorDefecto.Tasa16 => 0.16m,
            IvaPorDefecto.Tasa8 => 0.08m,
            IvaPorDefecto.Tasa0 => 0m,
            _ => null,
        };

    /// <summary>La tasa como clave de <c>c_TasaOCuota</c>, "0.160000"; null si es exento, que no está en ese catálogo.</summary>
    public static string? ClaveDeTasa(this IvaPorDefecto iva) =>
        iva.Tasa()?.ToString("0.000000", CultureInfo.InvariantCulture);

    /// <summary>
    /// Si entre las filas de esa tasa en <c>c_TasaOCuota</c> hay un traslado de IVA: otras son de IEPS o de retenciones. El
    /// SAT publica el 8 % como "IVA Crédito aplicado del 50%".
    /// </summary>
    public static bool EsTrasladoDeIva(ClaveSat fila) =>
        fila.Atributos.GetValueOrDefault("traslado") == "true"
        && fila.Atributos.GetValueOrDefault("impuesto")?.Split(' ')[0] == "IVA";

    public static ImpuestoDeProducto Traslado(this IvaPorDefecto iva) =>
        new(TipoDeImpuesto.Traslado, Impuesto, iva.Tasa() is null ? "Exento" : "Tasa", iva.Tasa());
}
