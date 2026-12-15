using Zurqen.Nucleo.Dominio.Comun;

namespace Zurqen.Nucleo.Dominio.Series;

/// <summary>Serie de folios de un tipo de documento. La toma de folios llega con RF-NUC-09 (S2).</summary>
public sealed class Serie : EntidadDeEmpresa
{
    /// <summary>Para EF Core.</summary>
    private Serie()
    {
        Prefijo = null!;
    }

    private Serie(TipoDocumento tipoDocumento, Prefijo prefijo)
    {
        TipoDocumento = tipoDocumento;
        Prefijo = prefijo;
    }

    public TipoDocumento TipoDocumento { get; private set; }

    public Prefijo Prefijo { get; private set; }

    public long SiguienteFolio { get; private set; } = 1;

    public static Resultado<Serie> Crear(TipoDocumento tipoDocumento, Prefijo prefijo)
    {
        ArgumentNullException.ThrowIfNull(prefijo);
        if (!Enum.IsDefined(tipoDocumento))
        {
            return ErrorDeValidacion.EnCampo("tipoDocumento", "El tipo de documento no existe.");
        }

        return new Serie(tipoDocumento, prefijo);
    }
}
