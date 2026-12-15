using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Aplicacion;

/// <summary>Confirma en una sola transacción los cambios hechos por los repositorios.</summary>
public interface IUnidadDeTrabajo
{
    /// <summary>Regresa <see cref="ErrorDeConflicto"/> si un cambio viola una restricción de unicidad.</summary>
    Task<Resultado> GuardarCambiosAsync(CancellationToken ct);
}
