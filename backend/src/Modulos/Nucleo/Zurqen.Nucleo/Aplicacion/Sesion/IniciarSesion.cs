using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Sesion;

/// <summary>RF-NUC-01: iniciar sesión con correo y contraseña.</summary>
public sealed record IniciarSesion(string? Correo, string? Contrasena);

/// <summary>
/// Contraseña correcta: la empresa activa y si falta el segundo factor (RF-NUC-02). Con
/// <paramref name="RequiereSegundoFactor"/> todavía no hay sesión: llega al verificar el código.
/// </summary>
public sealed record SesionIniciada(Guid UsuarioId, Guid EmpresaId, bool RequiereSegundoFactor);

public sealed class IniciarSesionManejador(
    IAutenticador autenticador,
    IMembresiasRepositorio membresias,
    BitacoraDeSesion bitacora,
    IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<IniciarSesion, SesionIniciada>
{
    public async Task<Resultado<SesionIniciada>> ManejarAsync(IniciarSesion comando, CancellationToken ct)
    {
        var errores = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(comando.Correo))
        {
            errores["correo"] = ["Escribe tu correo."];
        }

        if (string.IsNullOrEmpty(comando.Contrasena))
        {
            errores["contrasena"] = ["Escribe tu contraseña."];
        }

        if (errores.Count > 0)
        {
            return new ErrorDeValidacion(errores);
        }

        var verificacion = await autenticador.VerificarAsync(comando.Correo!, comando.Contrasena!, ct);
        if (verificacion is VerificacionDeCredenciales.Bloqueadas bloqueo)
        {
            return new ErrorDeBloqueo(MensajesDeSesion.CuentaBloqueada, bloqueo.Hasta);
        }

        if (verificacion is VerificacionDeCredenciales.RecienBloqueadas recien)
        {
            var registrado = await bitacora.RegistrarBloqueoAsync(
                recien.Usuario, empresaId: null, recien.Hasta, MotivoDeBloqueo.Contrasena, ct);
            return registrado.Error ?? new ErrorDeBloqueo(MensajesDeSesion.CuentaBloqueada, recien.Hasta);
        }

        if (verificacion is not VerificacionDeCredenciales.Correctas { Usuario: var usuario })
        {
            return new ErrorDeAutenticacion(MensajesDeSesion.CredencialesIncorrectas);
        }

        // La contraseña ya se verificó: decir por qué no puede entrar no revela nada a quien no la conoce.
        if (!usuario.Activo)
        {
            return new ErrorDeAcceso(MensajesDeSesion.CuentaDesactivada);
        }

        // Una persona con varias empresas entra a la primera que se le dio; elegir empresa llega con el SaaS.
        var activas = await membresias.ListarActivasAsync(usuario.Id, ct);
        if (activas.Count == 0)
        {
            return new ErrorDeAcceso(MensajesDeSesion.SinEmpresa);
        }

        var empresaId = activas[0].EmpresaId;
        if (usuario.SegundoFactorActivo)
        {
            await autenticador.AbrirInicioPendienteAsync(usuario, empresaId);
            return new SesionIniciada(usuario.Id, empresaId, RequiereSegundoFactor: true);
        }

        // Con segundo factor, el inicio se registra al verificar el código (CompletarInicioDeSesion).
        bitacora.RegistrarInicio(usuario, empresaId, MetodoDeInicio.Contrasena);
        if ((await unidadDeTrabajo.GuardarCambiosAsync(ct)).Error is { } error)
        {
            return error;
        }

        await autenticador.AbrirSesionAsync(usuario, empresaId);
        return new SesionIniciada(usuario.Id, empresaId, RequiereSegundoFactor: false);
    }
}
