using Zurqen.Nucleo.Dominio.Permisos;

namespace Zurqen.Nucleo.Aplicacion.Permisos;

/// <summary>Ajustes de permisos de las funciones de la empresa activa (RF-NUC-03).</summary>
public interface IAjustesDePermisoRepositorio
{
    Task<IReadOnlyList<AjusteDePermiso>> ListarAsync(CancellationToken ct);

    void Agregar(AjusteDePermiso ajuste);

    void Quitar(AjusteDePermiso ajuste);
}
