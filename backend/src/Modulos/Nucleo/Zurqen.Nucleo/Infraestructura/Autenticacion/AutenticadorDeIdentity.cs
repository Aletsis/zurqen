using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>Inicio de sesión con ASP.NET Core Identity y su cookie (S1, D3).</summary>
public sealed partial class AutenticadorDeIdentity(
    UserManager<UsuarioDeIdentidad> usuarios,
    SignInManager<UsuarioDeIdentidad> sesiones,
    IPasswordHasher<UsuarioDeIdentidad> cifrador,
    ILogger<AutenticadorDeIdentity> registro) : IAutenticador
{
    /// <summary>Se verifica contra él cuando el correo no existe, para tardar lo mismo que con un correo real.</summary>
    private static readonly Lazy<string> Senuelo = new(() =>
        new PasswordHasher<UsuarioDeIdentidad>().HashPassword(null!, Guid.NewGuid().ToString()));

    public async Task<VerificacionDeCredenciales> VerificarAsync(string correo, string contrasena, CancellationToken ct)
    {
        if (await usuarios.FindByNameAsync(correo) is not { } usuario)
        {
            cifrador.VerifyHashedPassword(null!, Senuelo.Value, contrasena);
            CorreoDesconocido(registro, CorreoElectronico.Normalizar(correo));
            return new VerificacionDeCredenciales.Incorrectas();
        }

        var resultado = await sesiones.CheckPasswordSignInAsync(usuario, contrasena, lockoutOnFailure: true);
        if (resultado.Succeeded)
        {
            return new VerificacionDeCredenciales.Correctas(usuario.Usuario);
        }

        if (resultado.IsLockedOut)
        {
            CuentaBloqueada(registro, usuario.Id);
            return new VerificacionDeCredenciales.Bloqueadas(usuario.Usuario.BloqueadoHasta!.Value);
        }

        return new VerificacionDeCredenciales.Incorrectas();
    }

    public Task AbrirSesionAsync(Usuario usuario, Guid empresaId)
    {
        List<Claim> claims = [new(ClaimsDeSesion.Empresa, empresaId.ToString())];
        if (usuario.DebeCambiarContrasena)
        {
            claims.Add(new(ClaimsDeSesion.DebeCambiarContrasena, bool.TrueString.ToLowerInvariant()));
        }

        return sesiones.SignInWithClaimsAsync(new UsuarioDeIdentidad(usuario), isPersistent: false, claims);
    }

    public Task CerrarSesionAsync() => sesiones.SignOutAsync();

    // Nunca se registra la contraseña. Los intentos con un correo desconocido no tienen empresa: van al registro
    // estructurado y no a la bitácora (S1, D7).
    [LoggerMessage(LogLevel.Warning, "Intento de inicio de sesión con un correo que no existe: {Correo}.")]
    private static partial void CorreoDesconocido(ILogger registro, string correo);

    [LoggerMessage(LogLevel.Warning, "La cuenta {UsuarioId} está bloqueada por intentos fallidos.")]
    private static partial void CuentaBloqueada(ILogger registro, Guid usuarioId);
}
