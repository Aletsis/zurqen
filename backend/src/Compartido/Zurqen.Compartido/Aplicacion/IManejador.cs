using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Aplicacion;

/// <summary>
/// Caso de uso: recibe un comando o una consulta y regresa un resultado.
/// Una interfaz común permite envolver los casos de uso con decoradores (bitácora, métricas)
/// sin tocar su código.
/// </summary>
public interface IManejador<in TSolicitud, TRespuesta>
{
    Task<Resultado<TRespuesta>> ManejarAsync(TSolicitud solicitud, CancellationToken ct);
}
