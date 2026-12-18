using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Usuarios;

/// <summary>
/// Personas. RLS deja ver a la persona con sesión y a quienes tienen membresía en la empresa activa (S1, D4).
/// Las entidades que regresa quedan en seguimiento: sus cambios se guardan con la unidad de trabajo.
/// </summary>
public interface IUsuariosRepositorio
{
    Task<Usuario?> ObtenerAsync(Guid id, CancellationToken ct);

    /// <summary>Si existe una persona con ese correo en cualquier empresa (no regresa sus datos).</summary>
    Task<bool> ExisteCorreoAsync(CorreoElectronico correo, CancellationToken ct);

    /// <summary>
    /// Busca por correo antes de que haya sesión, con la función <c>buscar_usuario_para_inicio_de_sesion</c>, y fija a
    /// la persona encontrada como usuario actual del alcance para que RLS deje leer y actualizar su fila.
    /// </summary>
    Task<Usuario?> ObtenerParaInicioDeSesionAsync(CorreoElectronico correo, CancellationToken ct);

    void Agregar(Usuario usuario);
}
