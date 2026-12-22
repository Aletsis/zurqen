using System.Text.Json.Serialization;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Compartido.Dominio;

/// <summary>
/// Una dirección en México: el domicilio fiscal de un cliente (RF-COM-01) o un lugar de entrega o servicio (RF-COM-07), y
/// después la de un pedido o un almacén. El estado no se captura: sale del código postal, en <c>c_CodigoPostal</c>.
/// Las longitudes son las de la Carta Porte.
/// </summary>
public sealed record Direccion
{
    public const int LongitudMaximaDeCalle = 100;
    public const int LongitudMaximaDeNumero = 55;
    public const int LongitudMaximaDeColonia = 120;
    public const int LongitudMaximaDeMunicipio = 120;
    public const int LongitudMaximaDeEstado = 100;

    private Direccion(
        string calle,
        string numeroExterior,
        string? numeroInterior,
        string colonia,
        string codigoPostal,
        string municipio,
        string estado)
    {
        Calle = calle;
        NumeroExterior = numeroExterior;
        NumeroInterior = numeroInterior;
        Colonia = colonia;
        CodigoPostal = codigoPostal;
        Municipio = municipio;
        Estado = estado;
    }

    public string Calle { get; }

    /// <summary>"S/N" si no tiene.</summary>
    public string NumeroExterior { get; }

    public string? NumeroInterior { get; }

    public string Colonia { get; }

    public string CodigoPostal { get; }

    /// <summary>El municipio o, en la Ciudad de México, la alcaldía.</summary>
    public string Municipio { get; }

    /// <summary>El nombre del estado del código postal, como lo da el catálogo del SAT.</summary>
    public string Estado { get; }

    /// <param name="codigoPostalEnCatalogo">
    /// Lo que se encontró de <see cref="DireccionCapturada.CodigoPostal"/> en <c>c_CodigoPostal</c>, vigente; null si no
    /// existe o no está vigente.
    /// </param>
    public static Resultado<Direccion> Crear(DireccionCapturada capturada, ClaveSat? codigoPostalEnCatalogo)
    {
        var calle = Limpiar(capturada.Calle);
        var exterior = Limpiar(capturada.NumeroExterior);
        var interior = Limpiar(capturada.NumeroInterior);
        var colonia = Limpiar(capturada.Colonia);
        var cp = Limpiar(capturada.CodigoPostal);
        var municipio = Limpiar(capturada.Municipio);

        var error = ErrorDeValidacion.Unir(
            Obligatorio("calle", calle, LongitudMaximaDeCalle, "La calle es obligatoria"),
            Obligatorio(
                "numeroExterior",
                exterior,
                LongitudMaximaDeNumero,
                "El número exterior es obligatorio",
                " Si no tiene, escribe S/N."),
            interior.Length > LongitudMaximaDeNumero
                ? ErrorDeValidacion.EnCampo(
                    "numeroInterior", $"El número interior admite hasta {LongitudMaximaDeNumero} caracteres.")
                : null,
            Obligatorio("colonia", colonia, LongitudMaximaDeColonia, "La colonia es obligatoria"),
            ReglasDeCodigoPostal.RevisarForma(cp) ?? ReglasDeCodigoPostal.RevisarVigencia(cp, codigoPostalEnCatalogo),
            Obligatorio("municipio", municipio, LongitudMaximaDeMunicipio, "El municipio o alcaldía es obligatorio"));
        return error is not null
            ? error
            : new Direccion(
                calle,
                exterior,
                interior.Length == 0 ? null : interior,
                colonia,
                cp,
                municipio,
                codigoPostalEnCatalogo!.Descripcion);
    }

    /// <summary>Reconstruye una dirección ya validada que viene de la base de datos.</summary>
    public static Direccion Reconstituir(
        string calle,
        string numeroExterior,
        string? numeroInterior,
        string colonia,
        string codigoPostal,
        string municipio,
        string estado) =>
        new(calle, numeroExterior, numeroInterior, colonia, codigoPostal, municipio, estado);

    private static string Limpiar(string? texto) => texto?.Trim() ?? string.Empty;

    private static ErrorDeValidacion? Obligatorio(
        string campo, string valor, int maximo, string obligatorio, string ayuda = "") =>
        valor.Length is 0 || valor.Length > maximo
            ? ErrorDeValidacion.EnCampo(campo, $"{obligatorio} y admite hasta {maximo} caracteres.{ayuda}")
            : null;
}

/// <summary>Una dirección como se captura. El estado no va: sale del código postal.</summary>
public sealed record DireccionCapturada(
    string? Calle,
    string? NumeroExterior,
    string? NumeroInterior,
    string? Colonia,
    string? CodigoPostal,
    string? Municipio)
{
    /// <summary>Sin nada capturado, salvo quizá el código postal. No viaja en la API.</summary>
    [JsonIgnore]
    public bool SoloCodigoPostal =>
        new[] { Calle, NumeroExterior, NumeroInterior, Colonia, Municipio }.All(string.IsNullOrWhiteSpace);
}
