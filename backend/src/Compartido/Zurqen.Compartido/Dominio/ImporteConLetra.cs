using System.Globalization;

namespace Zurqen.Compartido.Dominio;

/// <summary>Un importe en pesos como se escribe en un documento: "MIL CIENTO SESENTA PESOS 00/100 M.N.".</summary>
public static class ImporteConLetra
{
    private const long Millon = 1_000_000;

    /// <summary>Lo más que cabe en <c>numeric(18,2)</c>.</summary>
    private const decimal Maximo = 9_999_999_999_999_999.99m;

    private static string[] Unidades =>
    [
        "", "UN", "DOS", "TRES", "CUATRO", "CINCO", "SEIS", "SIETE", "OCHO", "NUEVE", "DIEZ", "ONCE", "DOCE", "TRECE", "CATORCE",
        "QUINCE", "DIECISÉIS", "DIECISIETE", "DIECIOCHO", "DIECINUEVE", "VEINTE", "VEINTIÚN", "VEINTIDÓS", "VEINTITRÉS",
        "VEINTICUATRO", "VEINTICINCO", "VEINTISÉIS", "VEINTISIETE", "VEINTIOCHO", "VEINTINUEVE",
    ];

    private static string[] Decenas => ["TREINTA", "CUARENTA", "CINCUENTA", "SESENTA", "SETENTA", "OCHENTA", "NOVENTA"];

    private static string[] Centenas =>
    [
        "", "CIENTO", "DOSCIENTOS", "TRESCIENTOS", "CUATROCIENTOS", "QUINIENTOS", "SEISCIENTOS", "SETECIENTOS", "OCHOCIENTOS",
        "NOVECIENTOS",
    ];

    /// <param name="importe">Con dos decimales y sin signo.</param>
    public static string EnPesos(decimal importe)
    {
        if (importe is < 0 or > Maximo || decimal.Round(importe, 2) != importe)
        {
            throw new ArgumentOutOfRangeException(nameof(importe), importe, "Debe ser positivo, con centavos completos.");
        }

        var pesos = (long)decimal.Truncate(importe);
        var centavos = ((int)((importe - pesos) * 100)).ToString("00", CultureInfo.InvariantCulture);
        // "UN MILLÓN DE PESOS", pero "UN MILLÓN UN PESOS".
        var de = pesos >= Millon && pesos % Millon == 0 ? "DE " : "";
        return $"{(pesos == 0 ? "CERO" : Entero(pesos))} {de}{(pesos == 1 ? "PESO" : "PESOS")} {centavos}/100 M.N.";
    }

    private static string Entero(long numero) => numero switch
    {
        >= Millon * Millon => Grupo(numero, Millon * Millon, "BILLÓN", "BILLONES"),
        >= Millon => Grupo(numero, Millon, "MILLÓN", "MILLONES"),
        // "MIL", nunca "UN MIL".
        >= 2000 => Unir($"{Entero(numero / 1000)} MIL", numero % 1000),
        >= 1000 => Unir("MIL", numero % 1000),
        100 => "CIEN",
        > 100 => Unir(Centenas[numero / 100], numero % 100),
        >= 30 => numero % 10 == 0 ? Decenas[(numero / 10) - 3] : $"{Decenas[(numero / 10) - 3]} Y {Unidades[numero % 10]}",
        _ => Unidades[numero],
    };

    private static string Grupo(long numero, long tamano, string singular, string plural) =>
        Unir($"{Entero(numero / tamano)} {(numero / tamano == 1 ? singular : plural)}", numero % tamano);

    private static string Unir(string mayor, long resto) => resto == 0 ? mayor : $"{mayor} {Entero(resto)}";
}
