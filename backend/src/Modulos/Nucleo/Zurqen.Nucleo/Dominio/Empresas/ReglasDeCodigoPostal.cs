using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Nucleo.Dominio.Empresas;

/// <summary>
/// El código postal del domicilio fiscal (RF-NUC-06) y el de expedición de una sucursal (RF-NUC-14) se revisan igual:
/// primero la forma y después que esté vigente en <c>c_CodigoPostal</c>. Los errores van en el campo codigoPostal.
/// </summary>
internal static class ReglasDeCodigoPostal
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
