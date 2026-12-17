using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;

namespace Zurqen.Nucleo.Aplicacion.Sesion;

public sealed record CerrarSesion;

/// <summary>
/// Cierra la sesión del navegador y lo registra en la bitácora de la empresa de la sesión (RF-NUC-05). Sin sesión no
/// hace nada ni registra: cerrar dos veces no es un error. Si no se pudo registrar, la sesión se cierra de todos modos.
/// </summary>
public sealed class CerrarSesionManejador(
    IAutenticador autenticador,
    IUsuarioActual usuarioActual,
    IEmpresaActual empresaActual,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<CerrarSesion, SinContenido>
{
    public async Task<Resultado<SinContenido>> ManejarAsync(CerrarSesion comando, CancellationToken ct)
    {
        if (usuarioActual.UsuarioId is { } usuarioId && empresaActual.EmpresaId is not null)
        {
            bitacora.Registrar(AccionesDelNucleo.SesionCerrada, AccionesDelNucleo.EntidadUsuario, usuarioId);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
        }

        await autenticador.CerrarSesionAsync();
        return SinContenido.Valor;
    }
}
