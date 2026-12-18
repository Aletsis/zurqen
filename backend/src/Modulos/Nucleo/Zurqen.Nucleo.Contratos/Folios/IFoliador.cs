using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Contratos.Folios;

/// <summary>Un folio ya apartado para el documento que se está guardando.</summary>
/// <param name="SucursalId">La sucursal de la serie: de ella salen el lugar y la hora de expedición (RF-NUC-14).</param>
/// <param name="Prefijo">Como se imprime antes del folio; es el atributo Serie del CFDI.</param>
public sealed record FolioTomado(Guid SerieId, Guid SucursalId, string Prefijo, long Folio);

/// <summary>Folios consecutivos por serie, sin huecos ni duplicados (RF-NUC-09).</summary>
public interface IFoliador
{
    /// <summary>
    /// Toma el siguiente folio de la serie en la transacción de la petición: quien pida otro de la misma serie espera a que
    /// <see cref="IUnidadDeTrabajo.GuardarCambiosAsync"/> lo confirme. Si el documento no se guarda, el folio no se consume.
    /// Llámalo al final, con el documento ya validado, para que los demás esperen lo menos posible.
    /// </summary>
    /// <returns>
    /// <see cref="ErrorNoEncontrado"/> si la serie no existe en la empresa activa, <see cref="ErrorDeRegla"/> si es de otro
    /// tipo de documento y <see cref="ErrorDeConflicto"/> si ella o su sucursal están desactivadas.
    /// </returns>
    Task<Resultado<FolioTomado>> TomarSiguienteAsync(Guid serieId, TipoDocumento tipoDocumento, CancellationToken ct);
}
