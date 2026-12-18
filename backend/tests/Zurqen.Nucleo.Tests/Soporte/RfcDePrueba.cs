namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>RFC con formato válido y prácticamente irrepetibles: el RFC es único entre todas las empresas.</summary>
internal static class RfcDePrueba
{
    private const string Letras = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    public static string Moral() => Aleatorio(3);

    public static string Fisica() => Aleatorio(4);

    private static string Aleatorio(int letras)
    {
        var azar = Random.Shared;
        var fecha = new DateOnly(2000, 1, 1).AddDays(azar.Next(36_500));
        return new string(azar.GetItems<char>(Letras, letras))
            + fecha.ToString("yyMMdd", System.Globalization.CultureInfo.InvariantCulture)
            + new string(azar.GetItems<char>(Letras + "0123456789", 2))
            + azar.Next(10);
    }
}
