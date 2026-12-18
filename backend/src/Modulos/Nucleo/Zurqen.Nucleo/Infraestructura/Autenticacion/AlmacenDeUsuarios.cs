using Microsoft.AspNetCore.Identity;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>
/// Almacén de Identity propio (S1, D4): la búsqueda por correo usa la función SECURITY DEFINER y lo demás pasa por
/// EF Core con RLS. Solo implementa lo que usan el inicio de sesión, el bloqueo y el sello de seguridad; las altas se
/// hacen con los casos de uso del Núcleo, no con <see cref="UserManager{TUser}.CreateAsync(TUser)"/>.
/// </summary>
public sealed class AlmacenDeUsuarios(NucleoDbContext db, IUsuariosRepositorio usuarios) :
    IUserPasswordStore<UsuarioDeIdentidad>,
    IUserSecurityStampStore<UsuarioDeIdentidad>,
    IUserLockoutStore<UsuarioDeIdentidad>
{
    private const string AltasConCasosDeUso = "Las personas se dan de alta y se borran con los casos de uso del Núcleo.";

    public Task<string> GetUserIdAsync(UsuarioDeIdentidad user, CancellationToken cancellationToken) =>
        Task.FromResult(user.Id.ToString());

    public Task<string?> GetUserNameAsync(UsuarioDeIdentidad user, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(user.Usuario.Correo.Valor);

    public Task SetUserNameAsync(UsuarioDeIdentidad user, string? userName, CancellationToken cancellationToken) =>
        throw new NotSupportedException("El correo se cambia con los casos de uso del Núcleo.");

    /// <summary>El correo ya se guarda normalizado (<see cref="NormalizadorDeCorreos"/>).</summary>
    public Task<string?> GetNormalizedUserNameAsync(UsuarioDeIdentidad user, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(user.Usuario.Correo.Valor);

    /// <summary>Identity lo llama en cada actualización; no hay columna aparte que llenar.</summary>
    public Task SetNormalizedUserNameAsync(
        UsuarioDeIdentidad user, string? normalizedName, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<IdentityResult> CreateAsync(UsuarioDeIdentidad user, CancellationToken cancellationToken) =>
        throw new NotSupportedException(AltasConCasosDeUso);

    public async Task<IdentityResult> UpdateAsync(UsuarioDeIdentidad user, CancellationToken cancellationToken)
    {
        await db.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success;
    }

    public Task<IdentityResult> DeleteAsync(UsuarioDeIdentidad user, CancellationToken cancellationToken) =>
        throw new NotSupportedException(AltasConCasosDeUso);

    public async Task<UsuarioDeIdentidad?> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
        Guid.TryParse(userId, out var id) && await usuarios.ObtenerAsync(id, cancellationToken) is { } usuario
            ? new UsuarioDeIdentidad(usuario)
            : null;

    public async Task<UsuarioDeIdentidad?> FindByNameAsync(
        string normalizedUserName, CancellationToken cancellationToken) =>
        CorreoElectronico.Crear(normalizedUserName) is { EsExito: true } correo
        && await usuarios.ObtenerParaInicioDeSesionAsync(correo.Valor, cancellationToken) is { } usuario
            ? new UsuarioDeIdentidad(usuario)
            : null;

    public Task SetPasswordHashAsync(UsuarioDeIdentidad user, string? passwordHash, CancellationToken cancellationToken)
    {
        user.Usuario.ActualizarCifrado(passwordHash!);
        return Task.CompletedTask;
    }

    public Task<string?> GetPasswordHashAsync(UsuarioDeIdentidad user, CancellationToken cancellationToken) =>
        Task.FromResult(user.Usuario.HashDeContrasena);

    public Task<bool> HasPasswordAsync(UsuarioDeIdentidad user, CancellationToken cancellationToken) =>
        Task.FromResult(user.Usuario.HashDeContrasena is not null);

    public Task SetSecurityStampAsync(UsuarioDeIdentidad user, string stamp, CancellationToken cancellationToken)
    {
        user.Usuario.EstablecerSello(stamp);
        return Task.CompletedTask;
    }

    public Task<string?> GetSecurityStampAsync(UsuarioDeIdentidad user, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(user.Usuario.SelloDeSeguridad);

    public Task<DateTimeOffset?> GetLockoutEndDateAsync(UsuarioDeIdentidad user, CancellationToken cancellationToken) =>
        Task.FromResult(user.Usuario.BloqueadoHasta);

    public Task SetLockoutEndDateAsync(
        UsuarioDeIdentidad user, DateTimeOffset? lockoutEnd, CancellationToken cancellationToken)
    {
        user.Usuario.BloquearHasta(lockoutEnd);
        return Task.CompletedTask;
    }

    public Task<int> IncrementAccessFailedCountAsync(UsuarioDeIdentidad user, CancellationToken cancellationToken) =>
        Task.FromResult(user.Usuario.RegistrarIntentoFallido());

    public Task ResetAccessFailedCountAsync(UsuarioDeIdentidad user, CancellationToken cancellationToken)
    {
        user.Usuario.ReiniciarIntentosFallidos();
        return Task.CompletedTask;
    }

    public Task<int> GetAccessFailedCountAsync(UsuarioDeIdentidad user, CancellationToken cancellationToken) =>
        Task.FromResult(user.Usuario.IntentosFallidos);

    /// <summary>El bloqueo aplica a todas las personas (RNF-SEG-04).</summary>
    public Task<bool> GetLockoutEnabledAsync(UsuarioDeIdentidad user, CancellationToken cancellationToken) =>
        Task.FromResult(true);

    public Task SetLockoutEnabledAsync(UsuarioDeIdentidad user, bool enabled, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public void Dispose()
    {
    }
}
