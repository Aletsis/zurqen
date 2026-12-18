using Zurqen.Nucleo.Dominio.Modulos;

namespace Zurqen.Nucleo.Aplicacion.Modulos;

public interface IModulosDeEmpresaRepositorio
{
    /// <summary>Los módulos que la empresa activa activó alguna vez, activos o no.</summary>
    Task<IReadOnlyList<ModuloDeEmpresa>> ListarAsync(CancellationToken ct);

    /// <summary>
    /// Como <see cref="ListarAsync"/>, pero bloquea la empresa hasta guardar, para que dos cambios simultáneos no dejen
    /// un módulo activo sin su dependencia.
    /// </summary>
    Task<IReadOnlyList<ModuloDeEmpresa>> ListarParaCambiarAsync(CancellationToken ct);

    void Agregar(ModuloDeEmpresa modulo);
}
