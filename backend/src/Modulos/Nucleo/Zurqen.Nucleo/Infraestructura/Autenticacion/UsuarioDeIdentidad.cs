using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>
/// La persona como la ve ASP.NET Core Identity: envuelve al <see cref="Dominio.Usuarios.Usuario"/> y comparte su id,
/// así el dominio no depende de Identity (S1, PR 3). No es una tabla: el almacén lee y escribe el usuario del dominio.
/// </summary>
public sealed class UsuarioDeIdentidad(Usuario usuario)
{
    public Usuario Usuario { get; } = usuario;

    public Guid Id => Usuario.Id;
}
