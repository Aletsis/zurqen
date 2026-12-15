using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Usuarios;

/// <summary>Membresías visibles: las de la empresa activa y las de la persona con sesión.</summary>
public interface IMembresiasRepositorio
{
    Task<Membresia?> ObtenerAsync(Guid empresaId, Guid usuarioId, CancellationToken ct);

    /// <summary>Membresías activas de la persona, en orden de alta.</summary>
    Task<IReadOnlyList<Membresia>> ListarActivasAsync(Guid usuarioId, CancellationToken ct);

    void Agregar(Membresia membresia);
}
