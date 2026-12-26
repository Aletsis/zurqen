using System.Text;
using System.Xml.Linq;
using Zurqen.Comercial.Contratos.Clientes;
using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Compartido.Aplicacion.Cifrado;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Infraestructura.Pac;
using Zurqen.Fiscal.Contratos.Impuestos;
using Zurqen.Fiscal.Dominio.Impuestos;
using Zurqen.Nucleo.Contratos.Empresas;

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

    /// <summary>
    /// RF-FAC-12: una laptop de $1,000 con 10 % y un libro exento de $100, con $50 de descuento sobre el total. A la laptop le
    /// tocan $145 y al libro, $5.
    /// </summary>
    public static DatosDeFactura DatosConDescuentos(params ImpuestoDeProducto[] impuestosDeLaptop)
    {
        var copias = new[] { ProductoDeFactura.De(Producto("Laptop", 1000m, impuestosDeLaptop)), ProductoDeFactura.De(Producto("Libro", 100m, IvaExento)) };
        var (diez, cincuenta) = (new DescuentoPorCalcular(TipoDeDescuento.Porcentaje, 10m), new DescuentoPorCalcular(TipoDeDescuento.Importe, 50m));
        var documento = new CalculadoraDeImpuestos().Calcular(
            [
                new PartidaPorCalcular(1m, 1000m, "02", copias[0].Traslados, copias[0].Retenciones, diez),
                new PartidaPorCalcular(1m, 100m, "02", copias[1].Traslados, copias[1].Retenciones),
            ],
            cincuenta).Valor;
        return Datos() with
        {
            Partidas =
            [
                new DatosDePartida(copias[0], 1m, 1000m, documento.Partidas[0], diez),
                new DatosDePartida(copias[1], 1m, 100m, documento.Partidas[1]),
            ],
            Documento = documento,
            Descuento = cincuenta,
        };
    }

    public static Factura EmitidaConDescuentos(params ImpuestoDeProducto[] impuestosDeLaptop)
    {
        var factura = Facturacion.Dominio.Facturas.Factura.Crear(DatosConDescuentos(impuestosDeLaptop));
        factura.Emitir(Emision(), Guid.CreateVersion7(), Ahora);
        return factura;
    }

    /// <summary>RF-FAC-14: las ventas de diciembre de 2026, con su total ya con IVA. Se expide en 22000, como <see cref="Emision"/>.</summary>
    public static DatosDeFactura DatosGlobales(params (string Folio, decimal Total, IvaDeVenta Iva)[] ventas)
    {
        if (ventas.Length == 0)
        {
            ventas = [("T-1", 116m, IvaDeVenta.Tasa16), ("T-2", 50m, IvaDeVenta.Exento)];
        }

        var documento = new CalculadoraDeImpuestos().Desglosar(
            [.. ventas.Select(v => new VentaPorDesglosar(v.Total, VentaDeGlobal.Traslado(v.Iva)))]).Valor;
        return new DatosDeFactura(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            ClienteDeFactura.PublicoEnGeneral("22000"),
            CondicionesDeFactura.Crear("S01", "PUE", "01", null).Valor,
            [.. ventas.Select((v, i) => VentaDeGlobal.Partida(v.Folio, v.Iva, documento.Partidas[i]))],
            documento,
            Global: PeriodoGlobal.Crear(Periodicidad.Mensual, 12, 2026).Valor);
    }

    public static Factura GlobalEmitida(params (string Folio, decimal Total, IvaDeVenta Iva)[] ventas)
    {
        var factura = Facturacion.Dominio.Facturas.Factura.Crear(DatosGlobales(ventas));
        factura.Emitir(Emision(), Guid.CreateVersion7(), Ahora);
        return factura;
    }

    public static Factura Factura(ClienteDeEmpresa? cliente = null, params ProductoDeEmpresa[] productos) =>
        Facturacion.Dominio.Facturas.Factura.Crear(Datos(cliente, productos));

    public static EmisionDeFactura Emision(long folio = 12, string clave = "clave-1") =>
        new("F", folio, new DateTime(2026, 12, 31, 23, 5, 9), "22000", clave);

    public static EmisorDeFactura Emisor => new(Zurqen.Compartido.Dominio.Rfc.Crear("ABC010101AB1").Valor, "ABC", "601");

    /// <summary>Una persona física en RESICO: una persona moral le retiene ISR (RF-FIS-03).</summary>
    public static EmisorDeEmpresa EmisorEnResico =>
        new(Zurqen.Compartido.Dominio.Rfc.Crear("XYZW850630AB1").Valor, "ANA LÓPEZ", "626");

    public static readonly Guid Empresa = Guid.CreateVersion7();

    /// <summary>La hora en que se emiten las de las pruebas.</summary>
    public static readonly DateTimeOffset Ahora = new(2027, 1, 5, 16, 0, 0, TimeSpan.Zero);

    /// <summary>Lo mínimo para el PAC simulado y para leer su timbre.</summary>
    public static byte[] Xml(string sello = "AA==") =>
        Encoding.UTF8.GetBytes($"""<c:Comprobante xmlns:c="http://www.sat.gob.mx/cfd/4" Sello="{sello}"><c:Emisor/></c:Comprobante>""");

    public static CuentaDePac Cuenta(string secreto = "x", string proveedor = "Simulado", ICifradorDeSecretos? cifrador = null, Guid? empresaId = null)
    {
        var cuenta = CuentaDePac.Crear(proveedor, AmbienteDelPac.Pruebas);
        cuenta.CambiarAcceso(
            FormaDeAcceso.Token,
            null,
            (cifrador ?? new CifradorFalso()).Cifrar(
                Encoding.UTF8.GetBytes(secreto), CuentaDePac.ContextoDelSecreto(empresaId ?? Empresa, cuenta.Id)));
        return cuenta;
    }

    public static Factura Emitida(ClienteDeEmpresa? cliente = null, params ProductoDeEmpresa[] productos)
    {
        var factura = Factura(cliente, productos);
        factura.Emitir(Emision(), Guid.CreateVersion7(), Ahora);
        return factura;
    }

    /// <summary>El CFDI de una factura emitida, con su sello y su timbre: lo que se guarda al timbrar.</summary>
    public static byte[] Timbrado(Factura factura, EmisorDeFactura? emisor = null, Action<XElement>? cambio = null)
    {
        var cfdi = XmlDelCfdi.Generar(factura, emisor ?? Emisor);
        cfdi.Root!.SetAttributeValue("NoCertificado", "30001000000500003416");
        cfdi.Root.SetAttributeValue("Certificado", "Q0VS");
        cfdi.Root.SetAttributeValue("Sello", "U0VMTE8gREVMIENTRA+/8=");
        cambio?.Invoke(cfdi.Root);
        var respuesta = new PacSimulado(new RelojFijo(Ahora)).TimbrarAsync(
            new CfdiParaElPac(Encoding.UTF8.GetBytes(cfdi.ToString()), null), new AccesoAlPac(AmbienteDelPac.Pruebas, FormaDeAcceso.Token, null, "x"), default);
        return Assert.IsType<RespuestaDelPac.Timbrado>(respuesta.Result).Xml;
    }
}
