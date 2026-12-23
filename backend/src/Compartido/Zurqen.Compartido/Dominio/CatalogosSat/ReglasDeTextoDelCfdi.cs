namespace Zurqen.Compartido.Dominio.CatalogosSat;

/// <summary>Los textos que van en un CFDI: nombres y descripciones.</summary>
public static class ReglasDeTextoDelCfdi
{
    /// <summary>
    /// El SAT separa con | los datos de la cadena original y no lo admite dentro de ellos, y un XML no admite caracteres de
    /// control, que a veces vienen al pegar de otro programa.
    /// </summary>
    public static ErrorDeValidacion? Revisar(string campo, string? texto) =>
        texto is null ? null
        : texto.Contains('|') ? ErrorDeValidacion.EnCampo(campo, "El SAT no admite el carácter | en las facturas. Quítalo.")
        : texto.Any(c => c < ' ' && c is not ('\t' or '\n' or '\r')) ? ErrorDeValidacion.EnCampo(
            campo, "El texto trae un carácter invisible que las facturas no admiten. Bórralo y escríbelo otra vez.")
        : null;
}
