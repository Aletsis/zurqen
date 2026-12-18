using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Instalacion;

namespace Zurqen.Nucleo.Aplicacion.Instalacion;

/// <summary>Cambia a propósito el modo guardado en la base; solo desde el Worker (RNF-SEG-06).</summary>
public sealed record CambiarModoDeInstalacion(string? Modo);

/// <summary>El modo que había (null si ningún host había arrancado con esta base) y el nuevo.</summary>
public sealed record ModoDeInstalacionCambiado(ModoDeInstalacion? Anterior, ModoDeInstalacion Nuevo);

/// <summary>
/// Bloquea la fila mientras la cambia. No va a la bitácora: la instalación no es de ninguna empresa, y la bitácora de
/// cada una solo la puede escribir quien la tiene activa. Queda la fecha del cambio en la tabla.
/// </summary>
public sealed class CambiarModoDeInstalacionManejador(
    IInstalacionRepositorio instalaciones, IUnidadDeTrabajo unidadDeTrabajo, TimeProvider reloj)
    : IManejador<CambiarModoDeInstalacion, ModoDeInstalacionCambiado>
{
    public async Task<Resultado<ModoDeInstalacionCambiado>> ManejarAsync(
        CambiarModoDeInstalacion comando, CancellationToken ct)
    {
        if (ModosDeInstalacion.Interpretar(comando.Modo) is not { } nuevo)
        {
            return ErrorDeValidacion.EnCampo(
                "modo",
                string.IsNullOrWhiteSpace(comando.Modo)
                    ? "Indica el modo: Dedicada o Compartida."
                    : "El modo debe ser Dedicada o Compartida.");
        }

        var ahora = reloj.GetUtcNow();
        var instalacion = await instalaciones.ObtenerParaCambiarAsync(ct);
        ModoDeInstalacion? anterior = instalacion?.Modo;
        if (instalacion is null)
        {
            instalaciones.Agregar(InstalacionGuardada.Fijar(nuevo, ahora));
        }
        else if (instalacion.CambiarModo(nuevo, ahora).Error is { } error)
        {
            return error;
        }

        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } errorAlGuardar ? errorAlGuardar : new ModoDeInstalacionCambiado(anterior, nuevo);
    }
}
