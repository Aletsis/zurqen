using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>Inicio de sesión con ASP.NET Core Identity y su cookie (S1, D3), con segundo factor (D6).</summary>
public sealed partial class AutenticadorDeIdentity(
    UserManager<UsuarioDeIdentidad> usuarios,
    SignInManager<UsuarioDeIdentidad> sesiones,
    IPasswordHasher<UsuarioDeIdentidad> cifrador,
    IUsuariosRepositorio repositorio,
    UsuarioActual usuarioActual,
    ILogger<AutenticadorDeIdentity> registro) : IAutenticador
{
    /// <summary>Claim del inicio pendiente con el sello de seguridad: si cambian las credenciales, el inicio vence.</summary>
    public const string ClaimDelSello = "sello";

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

        if (await BloqueadaHastaAsync(usuario.Usuario) is { } bloqueada)
        {
            return new VerificacionDeCredenciales.Bloqueadas(bloqueada);
        }

        if (await usuarios.CheckPasswordAsync(usuario, contrasena))
        {
            // Con segundo factor, los intentos fallidos se reinician hasta que el código sea correcto: si no, bastaría
            // con volver a escribir la contraseña para probar códigos sin límite.
            if (!usuario.Usuario.SegundoFactorActivo)
            {
                await usuarios.ResetAccessFailedCountAsync(usuario);
            }

            return new VerificacionDeCredenciales.Correctas(usuario.Usuario);
        }

        return await RegistrarIntentoFallidoAsync(usuario.Usuario) is { } hasta
            ? new VerificacionDeCredenciales.RecienBloqueadas(usuario.Usuario, hasta)
            : new VerificacionDeCredenciales.Incorrectas();
    }

    public async Task AbrirSesionAsync(Usuario usuario, Guid empresaId)
    {
        List<Claim> claims = [new(ClaimsDeSesion.Empresa, empresaId.ToString())];
        if (usuario.DebeCambiarContrasena)
        {
            claims.Add(new(ClaimsDeSesion.DebeCambiarContrasena, bool.TrueString.ToLowerInvariant()));
        }

        if (sesiones.Context.Request.Cookies.ContainsKey(RegistroDeAutenticacion.NombreDeCookieDelSegundoFactor))
        {
            await sesiones.Context.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
        }

        await sesiones.SignInWithClaimsAsync(new UsuarioDeIdentidad(usuario), isPersistent: false, claims);
    }

    public Task CerrarSesionAsync() => sesiones.SignOutAsync();

    public async Task AbrirInicioPendienteAsync(Usuario usuario, Guid empresaId)
    {
        var identidad = new ClaimsIdentity(
            [
                new(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
                new(ClaimsDeSesion.Empresa, empresaId.ToString()),
                new(ClaimDelSello, usuario.SelloDeSeguridad),
            ],
            IdentityConstants.TwoFactorUserIdScheme);

        // Una sesión anterior de la misma persona no debe seguir abierta mientras falta el código.
        await sesiones.Context.SignOutAsync(IdentityConstants.ApplicationScheme);
        await sesiones.Context.SignInAsync(IdentityConstants.TwoFactorUserIdScheme, new ClaimsPrincipal(identidad));
    }

    public async Task<InicioPendiente?> ObtenerInicioPendienteAsync(CancellationToken ct)
    {
        var pendiente = await sesiones.Context.AuthenticateAsync(IdentityConstants.TwoFactorUserIdScheme);
        if (pendiente.Principal is not { } principal
            || !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId)
            || !Guid.TryParse(principal.FindFirstValue(ClaimsDeSesion.Empresa), out var empresaId))
        {
            return null;
        }

        // Con la cookie de otra persona en el mismo navegador, el inicio pendiente no vale.
        if (usuarioActual.UsuarioId is { } otro && otro != usuarioId)
        {
            return null;
        }

        usuarioActual.Establecer(usuarioId);
        var usuario = await repositorio.ObtenerAsync(usuarioId, ct);
        return usuario is not null && usuario.SelloDeSeguridad == principal.FindFirstValue(ClaimDelSello)
            ? new InicioPendiente(usuario, empresaId)
            : null;
    }

    public async Task<DateTimeOffset?> BloqueadaHastaAsync(Usuario usuario) =>
        await usuarios.IsLockedOutAsync(new UsuarioDeIdentidad(usuario)) ? usuario.BloqueadoHasta : null;

    public async Task<DateTimeOffset?> RegistrarIntentoFallidoAsync(Usuario usuario)
    {
        await usuarios.AccessFailedAsync(new UsuarioDeIdentidad(usuario));
        if (await BloqueadaHastaAsync(usuario) is not { } hasta)
        {
            return null;
        }

        CuentaBloqueada(registro, usuario.Id);
        return hasta;
    }

    // Nunca se registra la contraseña ni el código. Los intentos con un correo desconocido no tienen empresa: van al
    // registro estructurado y no a la bitácora (S1, D7).
    [LoggerMessage(LogLevel.Warning, "Intento de inicio de sesión con un correo que no existe: {Correo}.")]
    private static partial void CorreoDesconocido(ILogger registro, string correo);

    [LoggerMessage(LogLevel.Warning, "La cuenta {UsuarioId} está bloqueada por intentos fallidos.")]
    private static partial void CuentaBloqueada(ILogger registro, Guid usuarioId);
}
