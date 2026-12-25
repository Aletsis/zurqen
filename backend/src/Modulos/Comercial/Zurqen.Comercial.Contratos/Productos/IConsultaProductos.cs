using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Comercial.Contratos.Productos;

public enum TipoDeImpuesto
{
    Traslado,
    Retencion,
}

/// <summary>
/// Un impuesto por defecto de un producto, con las claves del CFDI. Son los traslados: lo que se retiene depende también de quién
/// factura y a quién (<see cref="ReglasDeRetencion"/>).
/// </summary>
/// <param name="Impuesto">Su clave en <c>c_Impuesto</c>; el IVA es 002.</param>
/// <param name="Factor">Su clave en <c>c_TipoFactor</c>: Tasa o Exento.</param>
/// <param name="Tasa">0.16 es 16 %; null si es exento.</param>
public sealed record ImpuestoDeProducto(TipoDeImpuesto Tipo, string Impuesto, string Factor, decimal? Tasa);

/// <summary>Un producto o servicio de la empresa activa, como lo ven los demás módulos.</summary>
/// <param name="NumeroIdentificacion">El código con que lo maneja la empresa (NoIdentificacion en el CFDI).</param>
/// <param name="PrecioUnitario">En pesos, antes de impuestos, con hasta seis decimales.</param>
/// <param name="ObjetoImp">Su clave en <c>c_ObjetoImp</c>.</param>
/// <param name="Impuestos">Los que se proponen; vacía si no se desglosan (cualquier objeto de impuesto que no sea 02).</param>
/// <param name="RetencionDeIva">La que hace un cliente que es persona moral (RF-FIS-03).</param>
public sealed record ProductoDeEmpresa(
    Guid Id,
    string Descripcion,
    string? NumeroIdentificacion,
    string ClaveProdServ,
    string ClaveUnidad,
    decimal PrecioUnitario,
    string ObjetoImp,
    IReadOnlyList<ImpuestoDeProducto> Impuestos,
    bool Activo,
    RetencionDeIva RetencionDeIva = RetencionDeIva.Ninguna);

/// <summary>Productos y servicios de la empresa activa para los demás módulos (RF-COM-03): facturas y, después, pedidos.</summary>
public interface IConsultaProductos
{
    /// <summary>
    /// Los productos con esos ids, activos o dados de baja, sin un orden definido; los que no existen en la empresa activa
    /// no vienen. Quien los use en un documento nuevo revisa <see cref="ProductoDeEmpresa.Activo"/> y guarda el id y una
    /// copia de sus datos: si después cambian, el documento no.
    /// </summary>
    Task<IReadOnlyList<ProductoDeEmpresa>> ObtenerAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
}
