using Zurqen.Comercial.Contratos.Clientes;
using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Tests.Soporte;
using Zurqen.Fiscal.Contratos.Impuestos;

namespace Zurqen.Facturacion.Tests.Dominio;

/// <summary>RF-FAC-01: la factura lleva su propia copia de todo lo que usa.</summary>
public sealed class FacturaTests
{
    [Fact]
    public void Nace_como_borrador_con_la_copia_del_cliente()
    {
        var cliente = Crear.Cliente("Aceros Ñandú");

        var factura = Crear.Factura(cliente);

        Assert.Equal(EstadoDeFactura.Borrador, factura.Estado);
        Assert.Equal(ClienteDeFactura.De(cliente), factura.Cliente);
        Assert.Equal("aceros nandu aceros del norte xyz010101ab1", factura.Busqueda);
        Assert.Null(factura.OrigenModulo);
        Assert.Null(factura.OrigenDocumentoId);
    }

    [Fact]
    public void Un_cliente_sin_datos_fiscales_se_guarda_sin_receptor()
    {
        var factura = Crear.Factura(new ClienteDeEmpresa(Guid.CreateVersion7(), "Prospecto", null, null, true));

        Assert.Null(factura.Cliente.Receptor);
        Assert.Equal((null, null, null, null), (factura.Rfc, factura.NombreFiscal, factura.RegimenFiscal, factura.CodigoPostal));
        Assert.Equal("prospecto", factura.Busqueda);
    }

    [Fact]
    public void RF_FAC_02_al_emitirse_toma_su_folio_y_ya_no_se_cambia()
    {
        var factura = Crear.Factura();
        Assert.Null(factura.Emision);

        factura.Emitir(Crear.Emision(), Guid.CreateVersion7(), Crear.Ahora);

        Assert.Equal((EstadoDeFactura.PorTimbrar, Crear.Emision()), (factura.Estado, factura.Emision));
        Assert.Equal("F12", factura.Emision!.FolioCompleto);
        Assert.Equal("aceros aceros del norte xyz010101ab1 f12", factura.Busqueda);
        Assert.Throws<InvalidOperationException>(() => factura.Emitir(Crear.Emision(13), Guid.CreateVersion7(), Crear.Ahora));
        Assert.Throws<InvalidOperationException>(() => factura.Editar(Crear.Datos()));
        Assert.Equal(12, factura.Folio);
    }

    [Fact]
    public void Recuerda_el_documento_del_que_salio()
    {
        var origen = new OrigenDeFactura("comercial", Guid.CreateVersion7());

        var factura = Factura.Crear(Crear.Datos(), origen);

        Assert.Equal(("comercial", origen.DocumentoId), (factura.OrigenModulo, factura.OrigenDocumentoId));
    }

    [Fact]
    public void Las_partidas_conservan_su_orden_la_copia_del_producto_y_lo_que_calculo_el_motor()
    {
        ProductoDeEmpresa[] productos =
        [
            Crear.Producto("Laptop", 1000m),
            Crear.Producto("Honorarios", 500m, Crear.Iva16, Crear.RetencionDeIsr, Crear.RetencionDeIva),
        ];
        var datos = Crear.Datos(null, productos);

        var factura = Factura.Crear(datos);

        Assert.Equal([0, 1], factura.Partidas.Select(p => p.Orden));
        Assert.Equal(productos.Select(ProductoDeFactura.De), factura.Partidas.Select(p => p.Producto));
        Assert.Equal((1m, 1000m, 1000m), (factura.Partidas[0].Cantidad, factura.Partidas[0].ValorUnitario, factura.Partidas[0].Importe));
        Assert.Equal(
            [TipoDeImpuesto.Traslado, TipoDeImpuesto.Retencion, TipoDeImpuesto.Retencion],
            factura.Partidas[1].Impuestos.Select(i => i.Tipo));
        Assert.Equal([0, 0, 1], factura.Partidas[1].Impuestos.Select(i => i.Orden));
        Assert.Equivalent(datos.Documento, factura.Documento, strict: true);
    }

    [Fact]
    public void El_resumen_junta_por_tasa_y_un_exento_no_lleva_importe()
    {
        var factura = Crear.Factura(
            null,
            Crear.Producto("A", 100m),
            Crear.Producto("B", 200m),
            Crear.Producto("Libro", 50m, Crear.IvaExento),
            Crear.Producto("Honorarios", 500m, Crear.Iva16, Crear.RetencionDeIsr),
            Crear.Producto("Asesoría", 1000m, Crear.Iva16, Crear.RetencionDeIsr));

        Assert.Equal(
            [
                new ImpuestoCalculado("002", "Tasa", 0.16m, 1800m, 288m),
                new ImpuestoCalculado("002", "Exento", null, 50m, null),
            ],
            factura.Documento.Traslados);
        Assert.Equal([new RetencionDelDocumento("001", 18.75m)], factura.Documento.Retenciones);
        Assert.Equal((1850m, 288m, 18.75m, 2119.25m), (factura.Subtotal, factura.TotalTrasladado, factura.TotalRetenido, factura.Total));
    }

    [Fact]
    public void Editar_reemplaza_todo()
    {
        var factura = Crear.Factura(Crear.Cliente("Antes"), Crear.Producto("Laptop"), Crear.Producto("Mouse"));
        var datos = Crear.Datos(Crear.Cliente("Después"), Crear.Producto("Teclado", 10m)) with
        {
            Condiciones = Crear.Condiciones("PPD", "99", "Entregar en bodega"),
        };

        factura.Editar(datos);

        Assert.Equal((datos.SucursalId, datos.SerieId), (factura.SucursalId, factura.SerieId));
        Assert.Equal(datos.Cliente, factura.Cliente);
        Assert.Equal(("G03", "PPD", "99", "Entregar en bodega"),
            (factura.UsoCfdi, factura.MetodoPago, factura.FormaPago, factura.Observaciones));
        Assert.Equal(["Teclado"], factura.Partidas.Select(p => p.Descripcion));
        Assert.Equal(11.60m, factura.Total);
        Assert.StartsWith("despues ", factura.Busqueda);
    }

    [Fact]
    public void Dos_copias_de_un_producto_son_iguales_solo_si_coincide_todo_menos_el_precio()
    {
        var producto = Crear.Producto(impuestos: [Crear.Iva16, Crear.RetencionDeIsr]);
        var copia = ProductoDeFactura.De(producto);

        Assert.Equal(copia, ProductoDeFactura.De(producto with { PrecioUnitario = 1m }));
        Assert.Equal(copia.GetHashCode(), ProductoDeFactura.De(producto).GetHashCode());
        ProductoDeEmpresa[] distintos =
        [
            producto with { Id = Guid.CreateVersion7() },
            producto with { Descripcion = "Otra" },
            producto with { NumeroIdentificacion = null },
            producto with { ClaveProdServ = "01010101" },
            producto with { ClaveUnidad = "E48" },
            producto with { ObjetoImp = "01" },
            producto with { Impuestos = [Crear.IvaExento, Crear.RetencionDeIsr] },
            producto with { Impuestos = [Crear.Iva16] },
        ];
        Assert.All(distintos, d => Assert.NotEqual(copia, ProductoDeFactura.De(d)));
        Assert.False(copia.Equals(null));
    }
}
