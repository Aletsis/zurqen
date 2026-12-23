using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Nucleo.Dominio.Sucursales;

/// <summary>
/// Lo que se captura de una sucursal (RF-NUC-14), ya revisado y con la clave en mayúsculas. Los errores de la dirección van en
/// "direccion.&lt;campo&gt;".
/// </summary>
public sealed record DatosDeSucursal
{
    public const int LongitudMaximaDeClave = 10;
    public const int LongitudMaximaDeNombre = 100;

    /// <summary>El objeto en que van los errores de la dirección.</summary>
    public const string CampoDeLaDireccion = "direccion";

    private DatosDeSucursal(string clave, string nombre, Direccion direccion)
    {
        Clave = clave;
        Nombre = nombre;
        Direccion = direccion;
    }

    public string Clave { get; }

    public string Nombre { get; }

    /// <summary>Su código postal es el de expedición.</summary>
    public Direccion Direccion { get; }

    /// <param name="codigoPostalEnCatalogo">El de la dirección en <c>c_CodigoPostal</c>, vigente, o null.</param>
    public static Resultado<DatosDeSucursal> Crear(
        string? clave, string? nombre, DireccionCapturada? direccion, ClaveSat? codigoPostalEnCatalogo)
    {
        var claveNormalizada = clave?.Trim().ToUpperInvariant() ?? string.Empty;
        var nombreLimpio = nombre?.Trim() ?? string.Empty;
        var direccionValida = Direccion.Crear(
            direccion ?? new DireccionCapturada(null, null, null, null, null, null), codigoPostalEnCatalogo);

        var errorDeClave = claveNormalizada.Length is 0 or > LongitudMaximaDeClave
            || !claveNormalizada.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
            ? ErrorDeValidacion.EnCampo(
                "clave", "La clave es obligatoria y admite hasta 10 letras sin acento, números o guiones.")
            : null;
        var errorDeNombre = nombreLimpio.Length is 0 or > LongitudMaximaDeNombre
            ? ErrorDeValidacion.EnCampo("nombre", "El nombre es obligatorio y admite hasta 100 caracteres.")
            : null;

        return ErrorDeValidacion.Unir(
            errorDeClave,
            errorDeNombre,
            (direccionValida.Error as ErrorDeValidacion)?.Dentro(CampoDeLaDireccion)) is { } error
            ? error
            : new DatosDeSucursal(claveNormalizada, nombreLimpio, direccionValida.Valor);
    }
}
