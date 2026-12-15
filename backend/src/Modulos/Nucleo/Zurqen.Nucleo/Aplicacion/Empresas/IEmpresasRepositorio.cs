using Zurqen.Nucleo.Dominio.Empresas;

namespace Zurqen.Nucleo.Aplicacion.Empresas;

/// <summary>Empresas visibles: con RLS, solo la empresa activa.</summary>
public interface IEmpresasRepositorio
{
    Task<Empresa?> ObtenerAsync(Guid id, CancellationToken ct);

    void Agregar(Empresa empresa);
}
