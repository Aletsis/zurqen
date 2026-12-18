using Zurqen.Compartido.Aplicacion;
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

/// <summary>La empresa activa; que no haya o que no exista es un error de programación, no de quien llama.</summary>
internal static class EmpresaActiva
{
    public static async Task<Empresa> ObtenerActivaAsync(
        this IEmpresasRepositorio empresas, IEmpresaActual actual, CancellationToken ct) =>
        await empresas.ObtenerAsync(Id(actual), ct) ?? throw NoExiste();

    public static async Task<Empresa> ObtenerActivaParaCambiarAsync(
        this IEmpresasRepositorio empresas, IEmpresaActual actual, CancellationToken ct) =>
        await empresas.ObtenerParaCambiarAsync(Id(actual), ct) ?? throw NoExiste();

    private static Guid Id(IEmpresaActual actual) =>
        actual.EmpresaId ?? throw new InvalidOperationException("Los datos de la empresa exigen una empresa activa.");

    private static InvalidOperationException NoExiste() => new("La empresa activa no existe.");
}
