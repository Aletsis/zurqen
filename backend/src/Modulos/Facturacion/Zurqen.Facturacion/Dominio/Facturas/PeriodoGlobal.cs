using Zurqen.Compartido.Dominio;

namespace Zurqen.Facturacion.Dominio.Facturas;

/// <summary>
/// Cada cuánto se factura al público en general; su valor es la clave de <c>c_Periodicidad</c>. La bimestral (05) no está: es del
/// régimen de incorporación fiscal. Se guarda por nombre: no se renombra.
/// </summary>
public enum Periodicidad
{
    Diaria = 1,
    Semanal = 2,
    Quincenal = 3,
    Mensual = 4,
}

/// <summary>El periodo de las ventas de una factura global, como lo pide el nodo InformacionGlobal del CFDI (RF-FAC-14).</summary>
public sealed record PeriodoGlobal
{
    private PeriodoGlobal(Periodicidad periodicidad, int mes, int anio) => (Periodicidad, Mes, Anio) = (periodicidad, mes, anio);

    public Periodicidad Periodicidad { get; }

    /// <summary>De 1 a 12.</summary>
    public int Mes { get; }

    public int Anio { get; }

    /// <summary>En <c>c_Periodicidad</c>: "04".</summary>
    public string ClaveDePeriodicidad => ((int)Periodicidad).ToString("00");

    /// <summary>En <c>c_Meses</c>: "12".</summary>
    public string ClaveDeMes => Mes.ToString("00");

    public static Resultado<PeriodoGlobal> Crear(Periodicidad? periodicidad, int? mes, int? anio) =>
        ErrorDeValidacion.Unir(
            periodicidad is { } p && Enum.IsDefined(p)
                ? null
                : ErrorDeValidacion.EnCampo("periodicidad", "Elige si las ventas son de un día, una semana, una quincena o un mes."),
            mes is >= 1 and <= 12 ? null : ErrorDeValidacion.EnCampo("mes", "Elige el mes de las ventas."),
            anio is >= 2022 and <= 9999 ? null : ErrorDeValidacion.EnCampo("anio", "Escribe el año de las ventas, con cuatro dígitos.")) is { } error
            ? error
            : new PeriodoGlobal(periodicidad!.Value, mes!.Value, anio!.Value);

    /// <summary>Reconstruye uno ya validado, de la base de datos o de un CFDI.</summary>
    internal static PeriodoGlobal Reconstituir(Periodicidad periodicidad, int mes, int anio) => new(periodicidad, mes, anio);

    /// <summary>Por qué no puede ir en un CFDI con esa fecha; null si puede.</summary>
    public string? Revisar(DateOnly fecha) =>
        (Anio, Mes).CompareTo((fecha.Year, fecha.Month)) > 0
            ? "El periodo de la factura global todavía no empieza. Corrige el mes o el año."
            : Anio < fecha.Year - 1
                ? "El SAT solo admite ventas de este año o del anterior en una factura global. Corrige el año."
                : null;
}
