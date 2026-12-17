using Zurqen.Nucleo.Dominio.Empresas;

namespace Zurqen.Nucleo.Aplicacion.Empresas;

/// <summary>Empresas visibles: con RLS, solo la empresa activa.</summary>
public interface IEmpresasRepositorio
{
    /// <summary>Solo para leer: los cambios a la empresa que regresa no se guardan.</summary>
    Task<Empresa?> ObtenerAsync(Guid id, CancellationToken ct);

    /// <summary>En seguimiento: sus cambios se guardan con la unidad de trabajo.</summary>
    Task<Empresa?> ObtenerParaCambiarAsync(Guid id, CancellationToken ct);

    void Agregar(Empresa empresa);
}
