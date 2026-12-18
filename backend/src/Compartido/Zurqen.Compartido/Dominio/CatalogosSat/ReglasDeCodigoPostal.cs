namespace Zurqen.Compartido.Dominio.CatalogosSat;

/// <summary>
/// El código postal de la empresa (RF-NUC-06), el de expedición de una sucursal (RF-NUC-14) y el de un cliente
/// (RF-COM-01) se revisan igual: primero la forma y después que esté vigente en <c>c_CodigoPostal</c>. Los errores van en
/// el campo codigoPostal.
/// </summary>
public static class ReglasDeCodigoPostal
{
    public static ErrorDeValidacion? RevisarForma(string codigoPostal) =>
        codigoPostal.Length != 5 || !codigoPostal.All(char.IsAsciiDigit)
            ? ErrorDeValidacion.EnCampo("codigoPostal", "El código postal debe tener 5 dígitos.")
            : null;

    /// <param name="enCatalogo">La clave encontrada en el catálogo, o null si no existe o no está vigente.</param>
    public static ErrorDeValidacion? RevisarVigencia(string codigoPostal, ClaveSat? enCatalogo) =>
        enCatalogo is null
            ? ErrorDeValidacion.EnCampo(
                "codigoPostal", $"El código postal {codigoPostal} no está vigente en el catálogo del SAT.")
            : null;
}
