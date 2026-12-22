using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Dominio.Clientes;

/// <summary>Lo que se captura de una dirección de entrega o servicio (RF-COM-07).</summary>
public sealed record DatosDeDireccionDeCliente
{
    public const int LongitudMaximaDeNombre = 100;
    public const int LongitudMaximaDeReferencias = 250;
    public const int LongitudMaximaDeRecibe = 200;

    /// <summary>El objeto en que van los errores de la dirección.</summary>
    public const string CampoDeLaDireccion = "direccion";

    private DatosDeDireccionDeCliente(
        string nombre,
        Direccion direccion,
        string? referencias,
        string? recibe,
        string? telefono,
        bool paraEntrega,
        bool paraServicio)
    {
        Nombre = nombre;
        Direccion = direccion;
        Referencias = referencias;
        Recibe = recibe;
        Telefono = telefono;
        ParaEntrega = paraEntrega;
        ParaServicio = paraServicio;
    }

    public string Nombre { get; }

    public Direccion Direccion { get; }

    public string? Referencias { get; }

    public string? Recibe { get; }

    public string? Telefono { get; }

    public bool ParaEntrega { get; }

    public bool ParaServicio { get; }

    /// <param name="direccion">Sus errores van en "direccion.&lt;campo&gt;".</param>
    public static Resultado<DatosDeDireccionDeCliente> Crear(
        string? nombre,
        Resultado<Direccion> direccion,
        string? referencias,
        string? recibe,
        string? telefono,
        bool paraEntrega,
        bool paraServicio)
    {
        var limpio = nombre?.Trim() ?? string.Empty;
        var refs = referencias?.Trim() ?? string.Empty;
        var quien = recibe?.Trim() ?? string.Empty;
        var (digitos, errorDelTelefono) = ReglasDeTelefono.Revisar(telefono, "telefono");

        var error = ErrorDeValidacion.Unir(
            limpio.Length is 0 or > LongitudMaximaDeNombre
                ? ErrorDeValidacion.EnCampo(
                    "nombre",
                    $"Ponle un nombre de hasta {LongitudMaximaDeNombre} caracteres para reconocerla, como \"Bodega Apodaca\".")
                : null,
            (direccion.Error as ErrorDeValidacion)?.Dentro(CampoDeLaDireccion),
            refs.Length > LongitudMaximaDeReferencias
                ? ErrorDeValidacion.EnCampo(
                    "referencias", $"Las referencias admiten hasta {LongitudMaximaDeReferencias} caracteres.")
                : null,
            quien.Length > LongitudMaximaDeRecibe
                ? ErrorDeValidacion.EnCampo(
                    "recibe", $"El nombre de quien recibe admite hasta {LongitudMaximaDeRecibe} caracteres.")
                : null,
            errorDelTelefono,
            paraEntrega || paraServicio
                ? null
                : ErrorDeValidacion.EnCampo("paraEntrega", "Marca si es para entregas, para servicios o para ambos."));
        return error is not null
            ? error
            : new DatosDeDireccionDeCliente(
                limpio,
                direccion.Valor,
                refs.Length == 0 ? null : refs,
                quien.Length == 0 ? null : quien,
                digitos,
                paraEntrega,
                paraServicio);
    }

    internal static DatosDeDireccionDeCliente Reconstituir(
        string nombre,
        Direccion direccion,
        string? referencias,
        string? recibe,
        string? telefono,
        bool paraEntrega,
        bool paraServicio) =>
        new(nombre, direccion, referencias, recibe, telefono, paraEntrega, paraServicio);
}
