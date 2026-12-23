namespace Zurqen.Nucleo.Contratos.Sucursales;

/// <summary>Una sucursal de la empresa activa, como la ven los demás módulos.</summary>
/// <param name="CodigoPostal">
/// Código postal de expedición: es el lugar de expedición del CFDI y de él sale su hora local.
/// </param>
public sealed record SucursalDeEmpresa(Guid Id, string Clave, string Nombre, string CodigoPostal, bool Activa);

/// <summary>Sucursales de la empresa activa para los demás módulos (RF-NUC-14).</summary>
public interface IConsultaSucursales
{
    /// <summary>
    /// La sucursal, activa o no, o null si no existe en la empresa activa. Los documentos ya emitidos necesitan ver las
    /// desactivadas; quien emite uno nuevo revisa <see cref="SucursalDeEmpresa.Activa"/>.
    /// </summary>
    Task<SucursalDeEmpresa?> ObtenerAsync(Guid id, CancellationToken ct);

    /// <summary>Las activas, en orden de alta: las que se pueden elegir en un documento nuevo.</summary>
    Task<IReadOnlyList<SucursalDeEmpresa>> ListarActivasAsync(CancellationToken ct);
}
