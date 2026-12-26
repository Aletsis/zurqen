using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Fiscal.Contratos.Impuestos;

namespace Zurqen.Facturacion.Dominio.Facturas;

/// <summary>
/// Un producto como estaba al guardar la factura, sin su precio, que se captura en la partida. Si después cambia en el
/// catálogo, la factura no.
/// </summary>
/// <param name="Id">null en una venta de la factura global, que no es de un producto del catálogo.</param>
public sealed record ProductoDeFactura(
    Guid? Id,
    string Descripcion,
    string? NumeroIdentificacion,
    string ClaveProdServ,
    string ClaveUnidad,
    string ObjetoImp,
    IReadOnlyList<ImpuestoPorCalcular> Traslados,
    IReadOnlyList<ImpuestoPorCalcular> Retenciones)
{
    public static ProductoDeFactura De(ProductoDeEmpresa producto) =>
        new(
            producto.Id,
            producto.Descripcion,
            producto.NumeroIdentificacion,
            producto.ClaveProdServ,
            producto.ClaveUnidad,
            producto.ObjetoImp,
            DeTipo(producto, TipoDeImpuesto.Traslado),
            DeTipo(producto, TipoDeImpuesto.Retencion));

    /// <summary>Con las retenciones que le tocan en una factura.</summary>
    public static ProductoDeFactura De(ProductoDeEmpresa producto, RetencionesDeFactura retenciones) =>
        De(producto) with { Retenciones = retenciones.De(producto) };

    /// <summary>Compara también los impuestos uno por uno.</summary>
    public bool Equals(ProductoDeFactura? otro) =>
        otro is not null
        && (Id, Descripcion, NumeroIdentificacion, ClaveProdServ, ClaveUnidad, ObjetoImp)
            == (otro.Id, otro.Descripcion, otro.NumeroIdentificacion, otro.ClaveProdServ, otro.ClaveUnidad, otro.ObjetoImp)
        && Traslados.SequenceEqual(otro.Traslados)
        && Retenciones.SequenceEqual(otro.Retenciones);

    public override int GetHashCode() => Id.GetHashCode();

    private static IReadOnlyList<ImpuestoPorCalcular> DeTipo(ProductoDeEmpresa producto, TipoDeImpuesto tipo) =>
        [.. producto.Impuestos.Where(i => i.Tipo == tipo).Select(i => new ImpuestoPorCalcular(i.Impuesto, i.Factor, i.Tasa))];
}
