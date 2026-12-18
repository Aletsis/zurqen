namespace Zurqen.Compartido.Aplicacion;

/// <summary>La fecha de hoy en el centro de México, que es la que usan los catálogos del SAT para la vigencia.</summary>
public static class FechaDeMexico
{
    // static readonly a propósito: leer la zona horaria del sistema es caro y no tiene textos que mutar.
    private static readonly TimeZoneInfo Centro = TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City");

    public static DateOnly Hoy(TimeProvider reloj) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), Centro).DateTime);
}
