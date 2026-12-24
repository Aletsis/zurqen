using Zurqen.Comercial.Contratos.Clientes;
using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Fiscal.Contratos.Impuestos;
using Zurqen.Fiscal.Dominio.Impuestos;

namespace Zurqen.Facturacion.Tests.Soporte;

/// <summary>Atajos para armar facturas válidas en las pruebas.</summary>
internal static class Crear
{
    public static readonly ImpuestoDeProducto Iva16 = new(TipoDeImpuesto.Traslado, "002", "Tasa", 0.16m);
    public static readonly ImpuestoDeProducto IvaExento = new(TipoDeImpuesto.Traslado, "002", "Exento", null);
    public static readonly ImpuestoDeProducto RetencionDeIsr = new(TipoDeImpuesto.Retencion, "001", "Tasa", 0.0125m);
    public static readonly ImpuestoDeProducto RetencionDeIva = new(TipoDeImpuesto.Retencion, "002", "Tasa", 0.106667m);

    public static ClienteDeEmpresa Cliente(string nombre = "Aceros", string rfc = "XYZ010101AB1", bool activo = true) =>
        new(
            Guid.CreateVersion7(),
            nombre,
            new DatosFiscalesDeCliente(rfc, "ACEROS DEL NORTE", "601", "64000", "G03", null),
            null,
            activo);

    public static ProductoDeEmpresa Producto(
        string descripcion = "Laptop", decimal precio = 1000m, params ImpuestoDeProducto[] impuestos) =>
        new(
            Guid.CreateVersion7(),
            descripcion,
            "LAP-01",
            "43211503",
            "H87",
            precio,
            "02",
            impuestos.Length == 0 ? [Iva16] : impuestos,
            true);

    public static CondicionesDeFactura Condiciones(string metodo = "PUE", string forma = "03", string? observaciones = null) =>
        CondicionesDeFactura.Crear("G03", metodo, forma, observaciones).Valor;

    /// <summary>Los datos de una factura con una pieza de cada producto, a su precio de catálogo.</summary>
    public static DatosDeFactura Datos(ClienteDeEmpresa? cliente = null, params ProductoDeEmpresa[] productos)
    {
        var copias = (productos.Length == 0 ? [Producto()] : productos)
            .Select(p => (Copia: ProductoDeFactura.De(p), p.PrecioUnitario)).ToList();
        var documento = new CalculadoraDeImpuestos().Calcular(
            [.. copias.Select(c => new PartidaPorCalcular(
                1m, c.PrecioUnitario, c.Copia.ObjetoImp, c.Copia.Traslados, c.Copia.Retenciones))]).Valor;
        return new DatosDeFactura(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            ClienteDeFactura.De(cliente ?? Cliente()),
            Condiciones(),
            [.. copias.Select((c, i) => new DatosDePartida(c.Copia, 1m, c.PrecioUnitario, documento.Partidas[i]))],
            documento);
    }

    public static Factura Factura(ClienteDeEmpresa? cliente = null, params ProductoDeEmpresa[] productos) =>
        Facturacion.Dominio.Facturas.Factura.Crear(Datos(cliente, productos));

    public static EmisionDeFactura Emision(long folio = 12, string clave = "clave-1") =>
        new("F", folio, new DateTime(2026, 12, 31, 23, 5, 9), "22000", clave);

    public static Factura Emitida(ClienteDeEmpresa? cliente = null, params ProductoDeEmpresa[] productos)
    {
        var factura = Factura(cliente, productos);
        factura.Emitir(Emision());
        return factura;
    }
}
