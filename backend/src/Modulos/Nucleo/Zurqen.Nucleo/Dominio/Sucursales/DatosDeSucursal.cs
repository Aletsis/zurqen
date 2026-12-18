using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Nucleo.Dominio.Sucursales;

/// <summary>Lo que se captura de una sucursal (RF-NUC-14), con la forma revisada y la clave en mayúsculas.</summary>
public sealed record DatosDeSucursal
{
    public const int LongitudMaximaDeClave = 10;
    public const int LongitudMaximaDeNombre = 100;

    private DatosDeSucursal(string clave, string nombre, string codigoPostal)
    {
        Clave = clave;
        Nombre = nombre;
        CodigoPostal = codigoPostal;
    }

    public string Clave { get; }

    public string Nombre { get; }

    public string CodigoPostal { get; }

    public static Resultado<DatosDeSucursal> Crear(string? clave, string? nombre, string? codigoPostal)
    {
        var claveNormalizada = clave?.Trim().ToUpperInvariant() ?? string.Empty;
        var nombreLimpio = nombre?.Trim() ?? string.Empty;
        var cp = codigoPostal?.Trim() ?? string.Empty;

        var errorDeClave = claveNormalizada.Length is 0 or > LongitudMaximaDeClave
            || !claveNormalizada.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
            ? ErrorDeValidacion.EnCampo(
                "clave", "La clave es obligatoria y admite hasta 10 letras sin acento, números o guiones.")
            : null;
        var errorDeNombre = nombreLimpio.Length is 0 or > LongitudMaximaDeNombre
            ? ErrorDeValidacion.EnCampo("nombre", "El nombre es obligatorio y admite hasta 100 caracteres.")
            : null;

        return ErrorDeValidacion.Unir(errorDeClave, errorDeNombre, ReglasDeCodigoPostal.RevisarForma(cp)) is { } error
            ? error
            : new DatosDeSucursal(claveNormalizada, nombreLimpio, cp);
    }
}
