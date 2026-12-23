using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Aplicacion;

/// <summary>RF-FAC-01 y RF-FIS-02: el cálculo de lo que se captura y quién puede cambiar un precio.</summary>
public sealed class PartidasTests
{
    private readonly Escenario e = new();

    private static IReadOnlyDictionary<string, string[]> Errores<T>(Resultado<T> resultado) =>
        Assert.IsType<ErrorDeValidacion>(resultado.Error).Errores;

    private PartidaCapturada Laptop(string? cantidad = "1", string? precio = null) => new(e.Laptop.Id, cantidad, precio);

    [Fact]
    public async Task Calcula_sin_guardar()
    {
        var calculada = (await e.CalcularAsync(null, Laptop("2"), Laptop("0.5", "1,000.00"))).Valor;

        Assert.Equal(["2000.00", "500.00"], calculada.Importes);
        Assert.Equal(("2500.00", "2900.00"), (calculada.Totales.Subtotal, calculada.Totales.Total));
        Assert.Empty(e.Facturas.Guardadas);
        Assert.Equal(0, e.Unidad.Guardados);
    }

    [Fact]
    public async Task Los_errores_van_en_su_partida()
    {
        e.CambiaPrecios = true;

        var errores = Errores(await e.CalcularAsync(null, Laptop(), Laptop("dos", "gratis"), Laptop(null)));

        Assert.Equal(
            ["partidas.1.cantidad", "partidas.1.valorUnitario", "partidas.2.cantidad"], errores.Keys.Order());
        Assert.Equal(
            ["La cantidad debe ser mayor que cero, con hasta 12 enteros y 6 decimales."], errores["partidas.1.cantidad"]);
    }

    [Fact]
    public async Task Cada_partida_lleva_un_producto()
    {
        var errores = Errores(await e.CalcularAsync(null, Laptop(), null, new PartidaCapturada(null, "1", null)));

        Assert.Equal(["partidas.1.productoId", "partidas.2.productoId"], errores.Keys.Order());
        Assert.Equal(["Elige un producto o servicio del catálogo."], errores["partidas.1.productoId"]);
    }

    [Fact]
    public async Task Sin_partidas_no_hay_que_calcular()
    {
        Assert.Equal(["Agrega al menos una partida."], Errores(await e.CalcularAsync(null, null))["partidas"]);
        Assert.Equal(["Agrega al menos una partida."], Errores(await e.CalcularAsync(null))["partidas"]);
    }

    [Fact]
    public async Task Admite_hasta_500_partidas()
    {
        var quinientas = Enumerable.Repeat(Laptop(), PreparacionDePartidas.Maximo).ToArray();

        Assert.Equal("500000.00", (await e.CalcularAsync(null, quinientas)).Valor.Totales.Subtotal);
        Assert.Equal(
            ["Una factura admite hasta 500 partidas."],
            Errores(await e.CalcularAsync(null, [.. quinientas, Laptop()]))["partidas"]);
    }

    [Fact]
    public async Task RF_NUC_03_otro_precio_exige_el_permiso()
    {
        var errores = Errores(await e.CalcularAsync(null, Laptop(), Laptop(precio: "999.99")));

        Assert.Equal(["partidas.1.valorUnitario"], errores.Keys);
        Assert.Equal(
            ["El precio del catálogo es 1000.00. Para usar otro necesitas el permiso Cambiar precios."],
            errores["partidas.1.valorUnitario"]);
        Assert.False((await e.CrearAsync(e.Captura(Laptop(precio: "999.99")))).EsExito);

        e.CambiaPrecios = true;
        Assert.Equal("999.99", (await e.CalcularAsync(null, Laptop(precio: "999.99"))).Valor.Totales.Subtotal);
    }

    [Fact]
    public async Task Sin_el_permiso_se_conserva_el_precio_que_el_producto_ya_tenia_en_el_borrador()
    {
        var otro = Crear.Producto("Mouse", 50m);
        e.Productos.Add(otro);
        // Con otra partida en el borrador: basta que una lleve ese producto a ese precio.
        var mouse = new PartidaCapturada(otro.Id, "1", null);
        var id = (await e.CrearAsync(e.Captura(Laptop(), mouse))).Valor.Id;
        e.Cambiar(e.Laptop with { PrecioUnitario = 1200m });

        Assert.Equal("1000.00", (await e.CalcularAsync(id, Laptop(precio: "1000"))).Valor.Totales.Subtotal);
        Assert.Equal("1200.00", (await e.CalcularAsync(id, Laptop())).Valor.Totales.Subtotal);
        Assert.True((await e.EditarAsync(id, e.Captura(Laptop("2", "1000")))).EsExito);
        // Ni en una factura nueva, ni para otro producto, ni otro precio.
        Assert.False((await e.CalcularAsync(null, Laptop(precio: "1000"))).EsExito);
        Assert.False((await e.CalcularAsync(id, new PartidaCapturada(otro.Id, "1", "1000"))).EsExito);
        Assert.False((await e.CalcularAsync(id, Laptop(precio: "1100"))).EsExito);
    }

    [Fact]
    public async Task Calcula_un_borrador_con_un_producto_dado_de_baja()
    {
        var otro = Crear.Producto("Mouse", 50m);
        e.Productos.Add(otro);
        var id = (await e.CrearAsync(e.Captura(Laptop(), new PartidaCapturada(otro.Id, "1", null)))).Valor.Id;
        e.Cambiar(e.Laptop with { Activo = false });

        Assert.True((await e.CalcularAsync(id, Laptop())).EsExito);
        Assert.False((await e.CalcularAsync(null, Laptop())).EsExito);
        Assert.False((await e.CalcularAsync(Guid.CreateVersion7(), Laptop())).EsExito);
    }
}
