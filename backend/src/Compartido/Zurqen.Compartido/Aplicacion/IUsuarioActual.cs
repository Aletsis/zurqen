namespace Zurqen.Compartido.Aplicacion;

/// <summary>Persona con sesión en la petición o el proceso en curso.</summary>
public interface IUsuarioActual
{
    /// <summary>Null antes de iniciar sesión: la base de datos solo deja ver a las personas de la empresa activa.</summary>
    Guid? UsuarioId { get; }
}
