using Zurqen.Nucleo.Dominio.Comun;

namespace Zurqen.Nucleo.Aplicacion.Comun;

/// <summary>
/// Página pedida en una paginación por cursor: los elementos posteriores al último
/// de la página anterior, ordenados por id (UUID v7: por fecha de alta, al milisegundo).
/// </summary>
public sealed record SolicitudDePagina
{
    public const int LimitePorOmision = 50;
    public const int LimiteMaximo = 200;

    private SolicitudDePagina(Guid? despuesDe, int limite)
    {
        DespuesDe = despuesDe;
        Limite = limite;
    }

    /// <summary>Id del último elemento ya entregado; null para la primera página.</summary>
    public Guid? DespuesDe { get; }

    public int Limite { get; }

    /// <summary>Se lee un elemento de más para saber si hay otra página sin contar filas.</summary>
    public int CantidadALeer => Limite + 1;

    public static Resultado<SolicitudDePagina> Crear(string? cursor, int? limite)
    {
        var tamano = limite ?? LimitePorOmision;
        if (tamano is < 1 or > LimiteMaximo)
        {
            return ErrorDeValidacion.EnCampo("limite", $"El límite debe estar entre 1 y {LimiteMaximo}.");
        }

        if (string.IsNullOrEmpty(cursor))
        {
            return new SolicitudDePagina(null, tamano);
        }

        return CursorDePagina.Decodificar(cursor) is { } despuesDe
            ? new SolicitudDePagina(despuesDe, tamano)
            : ErrorDeValidacion.EnCampo("cursor", "El cursor no es válido.");
    }
}
