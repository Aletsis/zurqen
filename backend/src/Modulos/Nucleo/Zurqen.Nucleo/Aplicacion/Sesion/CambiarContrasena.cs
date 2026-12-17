using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Sesion;

/// <summary>RF-NUC-01: la persona cambia su contraseña (obligatorio si la que tiene es temporal).</summary>
public sealed record CambiarContrasena(string? ContrasenaActual, string? ContrasenaNueva);

public sealed class CambiarContrasenaManejador(
    IUsuarioActual usuarioActual,
    IEmpresaActual empresaActual,
    IUsuariosRepositorio usuarios,
    IContrasenas contrasenas,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    IAutenticador autenticador)
    : IManejador<CambiarContrasena, SinContenido>
{
    public async Task<Resultado<SinContenido>> ManejarAsync(CambiarContrasena comando, CancellationToken ct)
    {
        if (usuarioActual.UsuarioId is not { } usuarioId
            || empresaActual.EmpresaId is not { } empresaId
            || await usuarios.ObtenerAsync(usuarioId, ct) is not { Activo: true } usuario)
        {
            return new ErrorDeAutenticacion(MensajesDeSesion.SesionNoValida);
        }

        if (string.IsNullOrEmpty(comando.ContrasenaActual) || !contrasenas.Verificar(usuario, comando.ContrasenaActual))
        {
            return ErrorDeValidacion.EnCampo("contrasenaActual", "La contraseña actual no es correcta.");
        }

        if (ReglasDeContrasena.Validar(comando.ContrasenaNueva, "contrasenaNueva").Error is { } debil)
        {
            return debil;
        }

        if (comando.ContrasenaNueva == comando.ContrasenaActual)
        {
            return ErrorDeValidacion.EnCampo("contrasenaNueva", "La contraseña nueva debe ser distinta de la actual.");
        }

        var antes = new ContrasenaEnBitacora(usuario.DebeCambiarContrasena, usuario.BloqueadoHasta);
        usuario.CambiarContrasena(contrasenas.Cifrar(usuario, comando.ContrasenaNueva!));
        bitacora.Registrar(
            AccionesDelNucleo.ContrasenaCambiada,
            AccionesDelNucleo.EntidadUsuario,
            usuario.Id,
            antes,
            new ContrasenaEnBitacora(usuario.DebeCambiarContrasena, usuario.BloqueadoHasta));
        if ((await unidadDeTrabajo.GuardarCambiosAsync(ct)).Error is { } error)
        {
            return error;
        }

        // El sello cambió: se renueva la cookie de esta sesión (sin la marca de contraseña temporal) y las demás
        // sesiones de la persona dejan de valer.
        await autenticador.AbrirSesionAsync(usuario, empresaId);
        return SinContenido.Valor;
    }
}
