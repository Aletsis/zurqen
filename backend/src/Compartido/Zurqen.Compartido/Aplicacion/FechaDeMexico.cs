namespace Zurqen.Compartido.Aplicacion;

/// <summary>Fechas en el centro de México, que son las que usan los catálogos y los certificados del SAT.</summary>
public static class FechaDeMexico
{
    // static readonly a propósito: leer la zona horaria del sistema es caro y no tiene textos que mutar.
    private static readonly TimeZoneInfo Centro = TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City");

    public static DateOnly Hoy(TimeProvider reloj) => De(reloj.GetUtcNow());

    /// <summary>El día que es en el centro de México en ese instante.</summary>
    public static DateOnly De(DateTimeOffset instante) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, Centro).DateTime);
}
