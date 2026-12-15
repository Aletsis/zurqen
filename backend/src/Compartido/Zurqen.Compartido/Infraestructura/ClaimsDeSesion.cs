namespace Zurqen.Compartido.Infraestructura;

/// <summary>Claims propios que lleva la cookie de sesión, además del id de la persona (NameIdentifier).</summary>
public static class ClaimsDeSesion
{
    /// <summary>Empresa activa de la sesión.</summary>
    public const string Empresa = "empresa_id";

    /// <summary>Presente (con valor <c>true</c>) mientras la contraseña sea temporal.</summary>
    public const string DebeCambiarContrasena = "debe_cambiar_contrasena";
}
