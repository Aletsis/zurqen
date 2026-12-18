using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Instalacion;

namespace Zurqen.Nucleo.Aplicacion.Instalacion;

/// <summary>Revisa, al arrancar un host, que la base y la configuración digan el mismo modo (RNF-SEG-06).</summary>
public sealed record ComprobarInstalacion;

/// <summary>
/// La primera vez guarda el modo configurado; después, si la configuración dice otro, regresa por qué el servidor no
/// debe arrancar: un modo aplica reglas (por ejemplo, entrar con nombre de usuario) que no son seguras con los datos
/// del otro. No va a la bitácora: la instalación no es de ninguna empresa.
/// </summary>
public sealed class ComprobarInstalacionManejador(
    InstalacionConfigurada configurada, IInstalacionRepositorio instalaciones, TimeProvider reloj)
    : IManejador<ComprobarInstalacion, SinContenido>
{
    public async Task<Resultado<SinContenido>> ManejarAsync(ComprobarInstalacion solicitud, CancellationToken ct)
    {
        var guardada = await instalaciones.FijarSiFaltaAsync(configurada.Modo, reloj.GetUtcNow(), ct);
        if (guardada.Modo == configurada.Modo)
        {
            return SinContenido.Valor;
        }

        var configurado = InstalacionGuardada.Nombre(configurada.Modo);
        return new ErrorDeConflicto(
            $"La base de datos se instaló como {InstalacionGuardada.Nombre(guardada.Modo)} y "
            + $"{SeguridadDelHost.ClaveModoDeInstalacion} dice {configurado}. Si el cambio es a propósito, hazlo "
            + $"primero con el Worker (cambiar-modo-de-instalacion --modo {configurado}); si no, corrige "
            + $"{SeguridadDelHost.ClaveModoDeInstalacion}.");
    }
}
