using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Contratos.Impuestos;

namespace Zurqen.Facturacion.Dominio.Facturas;

/// <summary>Una partida lista para guardarse: lo capturado, el producto como está hoy y lo que calculó el motor.</summary>
public sealed record DatosDePartida(
    ProductoDeFactura Producto, decimal Cantidad, decimal ValorUnitario, PartidaCalculada Calculada);

/// <summary>
/// Un concepto de la factura (RF-FAC-01), con el id del producto y una copia de sus datos. No se edita: al guardar la
/// factura, sus partidas se reemplazan.
/// </summary>
public sealed class PartidaDeFactura : EntidadDeEmpresa
{
    private readonly List<ImpuestoDePartida> impuestos = [];

    /// <summary>Para EF Core.</summary>
    private PartidaDeFactura()
    {
        Descripcion = ClaveProdServ = ClaveUnidad = ObjetoImp = string.Empty;
    }

    internal PartidaDeFactura(int orden, DatosDePartida datos)
    {
        Orden = orden;
        var producto = datos.Producto;
        ProductoId = producto.Id;
        Descripcion = producto.Descripcion;
        NumeroIdentificacion = producto.NumeroIdentificacion;
        ClaveProdServ = producto.ClaveProdServ;
        ClaveUnidad = producto.ClaveUnidad;
        ObjetoImp = producto.ObjetoImp;
        Cantidad = datos.Cantidad;
        ValorUnitario = datos.ValorUnitario;
        Importe = datos.Calculada.Importe;
        impuestos.AddRange(datos.Calculada.Traslados.Select((i, n) => new ImpuestoDePartida(TipoDeImpuesto.Traslado, n, i)));
        impuestos.AddRange(datos.Calculada.Retenciones.Select((i, n) => new ImpuestoDePartida(TipoDeImpuesto.Retencion, n, i)));
    }

    public Guid FacturaId { get; private set; }

    /// <summary>Su lugar en la factura, desde 0.</summary>
    public int Orden { get; private set; }

    public Guid ProductoId { get; private set; }

    public string Descripcion { get; private set; }

    public string? NumeroIdentificacion { get; private set; }

    public string ClaveProdServ { get; private set; }

    public string ClaveUnidad { get; private set; }

    public string ObjetoImp { get; private set; }

    public decimal Cantidad { get; private set; }

    /// <summary>En pesos, antes de impuestos.</summary>
    public decimal ValorUnitario { get; private set; }

    /// <summary>Cantidad por valor unitario, en centavos.</summary>
    public decimal Importe { get; private set; }

    public IReadOnlyList<ImpuestoDePartida> Impuestos => impuestos;

    /// <summary>La copia del producto que lleva la partida.</summary>
    public ProductoDeFactura Producto =>
        new(
            ProductoId,
            Descripcion,
            NumeroIdentificacion,
            ClaveProdServ,
            ClaveUnidad,
            ObjetoImp,
            PorCalcular(TipoDeImpuesto.Traslado),
            PorCalcular(TipoDeImpuesto.Retencion));

    internal PartidaCalculada Calculada =>
        new(Importe, [.. DeTipo(TipoDeImpuesto.Traslado)], [.. DeTipo(TipoDeImpuesto.Retencion)]);

    private IReadOnlyList<ImpuestoPorCalcular> PorCalcular(TipoDeImpuesto tipo) =>
        [.. DeTipo(tipo).Select(i => new ImpuestoPorCalcular(i.Impuesto, i.Factor, i.Tasa))];

    private IEnumerable<ImpuestoCalculado> DeTipo(TipoDeImpuesto tipo) =>
        impuestos.Where(i => i.Tipo == tipo).OrderBy(i => i.Orden).Select(i => i.Calculado);
}
