using Zurqen.Compartido.Aplicacion;

namespace Zurqen.Compartido.Infraestructura;

/// <summary>Implementación con alcance por petición; la llenan la sesión y el inicio de sesión.</summary>
public sealed class UsuarioActual : IUsuarioActual
{
    public Guid? UsuarioId { get; private set; }

    public void Establecer(Guid usuarioId)
    {
        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("El id de usuario no puede ser vacío.", nameof(usuarioId));
        }

        if (UsuarioId is not null && UsuarioId != usuarioId)
        {
            throw new InvalidOperationException("El usuario actual ya fue establecido para este alcance.");
        }

        UsuarioId = usuarioId;
    }

    /// <summary>
    /// Quita al usuario cuando su cookie no pasó la validación: la petición sigue como anónima y puede iniciar sesión
    /// con otra cuenta.
    /// </summary>
    public void Olvidar() => UsuarioId = null;
}
