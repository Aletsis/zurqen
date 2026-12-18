using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Aplicacion.Instalacion;

/// <summary>Lo que la pantalla de inicio necesita saber de la instalación antes de que alguien entre.</summary>
public sealed record ObtenerInstalacion;

/// <summary>
/// Solo si se puede entrar con nombre de usuario (RF-NUC-12), para la etiqueta del campo; no dice el modo ni nada más
/// de la instalación a quien no ha entrado.
/// </summary>
public sealed record InstalacionDto(bool AceptaNombreDeUsuario);

/// <summary>
/// Sale de la configuración del servidor, nunca de la petición (RNF-SEG-06); que coincida con la base lo revisa el
/// host al arrancar.
/// </summary>
public sealed class ObtenerInstalacionManejador(InstalacionConfigurada configurada)
    : IManejador<ObtenerInstalacion, InstalacionDto>
{
    public Task<Resultado<InstalacionDto>> ManejarAsync(ObtenerInstalacion solicitud, CancellationToken ct) =>
        Task.FromResult<Resultado<InstalacionDto>>(
            new InstalacionDto(configurada.Modo == ModoDeInstalacion.Dedicada));
}
