using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Usuarios;

/// <summary>
/// Nombre de una persona en tres partes (RF-NUC-11): nombre y apellido paterno obligatorios, apellido materno opcional.
/// Cada parte se guarda sin espacios en los extremos ni espacios repetidos.
/// </summary>
public sealed record NombreDePersona
{
    /// <summary>El de antes del PR 10 del S1 cabía completo en "nombre", así que conserva su longitud.</summary>
    public const int LongitudMaximaDelNombre = 200;

    public const int LongitudMaximaDelApellido = 100;

    private NombreDePersona(string nombre, string apellidoPaterno, string? apellidoMaterno)
    {
        Nombre = nombre;
        ApellidoPaterno = apellidoPaterno;
        ApellidoMaterno = apellidoMaterno;
    }

    public string Nombre { get; }

    public string ApellidoPaterno { get; }

    public string? ApellidoMaterno { get; }

    /// <summary>Como se muestra en Usuarios, la bitácora, los filtros y la sesión.</summary>
    public string Completo => Unir(Nombre, ApellidoPaterno, ApellidoMaterno);

    /// <summary>Valida las tres partes y regresa los errores de todas a la vez (400).</summary>
    public static Resultado<NombreDePersona> Crear(string? nombre, string? apellidoPaterno, string? apellidoMaterno)
    {
        var errores = new Dictionary<string, string[]>();
        var n = Limpiar(nombre);
        var paterno = Limpiar(apellidoPaterno);
        var materno = Limpiar(apellidoMaterno);

        if (n.Length is 0 or > LongitudMaximaDelNombre)
        {
            errores["nombre"] = [$"El nombre es obligatorio y admite hasta {LongitudMaximaDelNombre} caracteres."];
        }

        if (paterno.Length is 0 or > LongitudMaximaDelApellido)
        {
            errores["apellidoPaterno"] =
                [$"El apellido paterno es obligatorio y admite hasta {LongitudMaximaDelApellido} caracteres."];
        }

        if (materno.Length > LongitudMaximaDelApellido)
        {
            errores["apellidoMaterno"] = [$"El apellido materno admite hasta {LongitudMaximaDelApellido} caracteres."];
        }

        return errores.Count > 0
            ? new ErrorDeValidacion(errores)
            : new NombreDePersona(n, paterno, materno.Length == 0 ? null : materno);
    }

    /// <summary>
    /// Une las partes que tienen texto. Las personas dadas de alta antes del PR 10 tienen su nombre completo en
    /// <paramref name="nombre"/> y el apellido paterno vacío hasta que alguien lo capture.
    /// </summary>
    public static string Unir(string nombre, string apellidoPaterno, string? apellidoMaterno) =>
        string.Join(' ', new[] { nombre, apellidoPaterno, apellidoMaterno }.Where(p => !string.IsNullOrEmpty(p)));

    public override string ToString() => Completo;

    private static string Limpiar(string? texto) =>
        string.Join(' ', (texto ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}
