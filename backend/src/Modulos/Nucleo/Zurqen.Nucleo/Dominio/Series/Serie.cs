using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Dominio.Sucursales;

namespace Zurqen.Nucleo.Dominio.Series;

/// <summary>
/// Serie de folios de un tipo de documento en una sucursal (RF-NUC-09). Se desactiva, pero no se borra: sus documentos la
/// siguen mostrando. Mientras una sucursal tenga series activas de un tipo, una de ellas es la predeterminada.
/// </summary>
public sealed class Serie : EntidadDeEmpresa
{
    /// <summary>Para EF Core.</summary>
    private Serie()
    {
        Prefijo = null!;
    }

    private Serie(Guid sucursalId, TipoDocumento tipoDocumento, Prefijo prefijo, bool predeterminada)
    {
        SucursalId = sucursalId;
        TipoDocumento = tipoDocumento;
        Prefijo = prefijo;
        Predeterminada = predeterminada;
    }

    public Guid SucursalId { get; private set; }

    public TipoDocumento TipoDocumento { get; private set; }

    /// <summary>Único en la empresa entre las series del mismo tipo: prefijo y folio identifican al documento.</summary>
    public Prefijo Prefijo { get; private set; }

    /// <summary>Solo lo avanza el foliador, en la base de datos.</summary>
    public long SiguienteFolio { get; private set; } = 1;

    public bool Activa { get; private set; } = true;

    /// <summary>La que se propone al hacer un documento de su tipo en su sucursal.</summary>
    public bool Predeterminada { get; private set; }

    public bool TieneFolios => SiguienteFolio > 1;

    /// <param name="hayPredeterminada">Si la sucursal ya tiene una predeterminada de ese tipo; si no, lo será esta.</param>
    public static Resultado<Serie> Crear(
        Sucursal sucursal, TipoDocumento tipoDocumento, Prefijo prefijo, bool hayPredeterminada)
    {
        if (!Enum.IsDefined(tipoDocumento))
        {
            return ErrorDeValidacion.EnCampo("tipoDocumento", "El tipo de documento no existe.");
        }

        if (!sucursal.Activa)
        {
            return new ErrorDeRegla($"{sucursal.Nombre} está desactivada; actívala antes de agregarle series.");
        }

        return new Serie(sucursal.Id, tipoDocumento, prefijo, !hayPredeterminada);
    }

    /// <summary>Regresa si cambió algo. Con folios tomados no se puede: ya hay documentos con ese prefijo.</summary>
    public Resultado<bool> CambiarPrefijo(Prefijo prefijo)
    {
        if (prefijo == Prefijo)
        {
            return false;
        }

        if (TieneFolios)
        {
            return new ErrorDeRegla(
                $"La serie {Prefijo} ya tiene folios tomados y su prefijo no se puede cambiar; desactívala y crea otra.");
        }

        Prefijo = prefijo;
        return true;
    }

    /// <param name="hayPredeterminada">Si la sucursal ya tiene una predeterminada de este tipo; si no, lo será esta.</param>
    public void Activar(bool hayPredeterminada)
    {
        Activa = true;
        Predeterminada = !hayPredeterminada;
    }

    /// <summary>La predeterminada solo se desactiva si es la última activa de su tipo en la sucursal.</summary>
    public Resultado Desactivar(bool hayOtraActiva)
    {
        if (Predeterminada && hayOtraActiva)
        {
            return new ErrorDeRegla(
                $"{Prefijo} es la serie predeterminada para {TipoDocumento.EnPlural()}; elige otra antes de desactivarla.");
        }

        Activa = false;
        Predeterminada = false;
        return Resultado.Exito();
    }

    /// <summary>Quien llama le quita antes la marca a la anterior.</summary>
    public Resultado HacerPredeterminada()
    {
        if (!Activa)
        {
            return new ErrorDeRegla($"La serie {Prefijo} está desactivada; actívala antes de hacerla predeterminada.");
        }

        Predeterminada = true;
        return Resultado.Exito();
    }
}
