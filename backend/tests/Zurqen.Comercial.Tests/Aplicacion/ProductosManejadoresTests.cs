using Zurqen.Comercial.Aplicacion.Productos;
using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Comercial.Dominio.Productos;
using Zurqen.Comercial.Tests.Soporte;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Comercial.Tests.Aplicacion;

/// <summary>RF-COM-03 y RF-NUC-05: alta, edición, baja y consulta de productos y servicios.</summary>
public sealed class ProductosManejadoresTests
{
    private static readonly ErrorNoEncontrado NoExiste = new("El producto o servicio no existe.");

    private readonly ProductosEnMemoria productos = new();
    private readonly CatalogosFalsos catalogos = new();
    private readonly BitacoraEnMemoria bitacora = new();
    private readonly UnidadDeTrabajoFalsa unidad = new();

    // A las 5:00 UTC del 1 de enero todavía es 31 de diciembre en el centro de México.
    private readonly RelojFijo reloj = new(new DateTimeOffset(2027, 1, 1, 5, 0, 0, TimeSpan.Zero));

    private static UnidadDeTrabajoFalsa QueFalla(Error error) => new(Resultado.Fallo(error));

    private Task<Resultado<ProductoDto>> Alta(ProductoCapturado datos, IUnidadDeTrabajo? otra = null) =>
        new CrearProductoManejador(productos, catalogos, bitacora, otra ?? unidad, reloj)
            .ManejarAsync(new CrearProducto(datos), default);

    private Task<Resultado<ProductoDto>> Editar(Guid id, CambiosDeProducto datos, IUnidadDeTrabajo? otra = null) =>
        new EditarProductoManejador(productos, catalogos, bitacora, otra ?? unidad, reloj)
            .ManejarAsync(new EditarProducto(id, datos), default);

    private Task<Resultado<ProductoDto>> Precio(Guid id, string? precio, IUnidadDeTrabajo? otra = null) =>
        new CambiarPrecioManejador(productos, bitacora, otra ?? unidad)
            .ManejarAsync(new CambiarPrecio(id, precio), default);

    private Task<Resultado<SinContenido>> Baja(Guid id, IUnidadDeTrabajo? otra = null) =>
        new DesactivarProductoManejador(productos, bitacora, otra ?? unidad)
            .ManejarAsync(new DesactivarProducto(id), default);

    private Task<Resultado<Pagina<ProductoDto>>> Listar(string? buscar = null, string? cursor = null, int? limite = null) =>
        new ListarProductosManejador(productos).ManejarAsync(new ListarProductos(buscar, cursor, limite), default);

    private Producto Guardado(string descripcion = "Laptop")
    {
        var producto = Crear.Producto(descripcion);
        productos.Agregar(producto);
        return producto;
    }

    private static ProductoEnBitacora EnBitacora(string precio = "15999.90", bool activo = true) =>
        new("Laptop", "LAP-01", "43211503", "H87", precio, "02", IvaPorDefecto.Tasa16, RetencionDeIva.Ninguna, activo);

    private void NadaSeGuardo()
    {
        Assert.Equal(0, unidad.Guardados);
        Assert.Empty(bitacora.Registros);
    }

    [Fact]
    public async Task El_alta_guarda_registra_y_regresa_el_producto()
    {
        var dto = (await Alta(Crear.Laptop())).Valor;

        var guardado = Assert.Single(productos.Guardados);
        Assert.Equal(
            new ProductoDto(guardado.Id, "Laptop", "LAP-01", "43211503", "H87", "15999.90", "02", IvaPorDefecto.Tasa16,
                RetencionDeIva.Ninguna),
            dto);
        Assert.Equal(1, unidad.Guardados);
        Assert.Equal([new DateOnly(2026, 12, 31)], catalogos.Fechas.Distinct());
        Assert.Equal(
            new RegistroPedido("producto.creado", "producto", guardado.Id, null, EnBitacora()),
            Assert.Single(bitacora.Registros));
    }

    [Fact]
    public async Task El_alta_mal_formada_no_consulta_los_catalogos()
    {
        var error = Assert.IsType<ErrorDeValidacion>((await Alta(Crear.Laptop(precio: "gratis"))).Error);

        Assert.Equal(["precioUnitario"], error.Errores.Keys);
        var todo = Assert.IsType<ErrorDeValidacion>((await Alta(Crear.Laptop("", "0"))).Error);
        Assert.Equal(["descripcion", "precioUnitario"], todo.Errores.Keys.Order());
        Assert.Empty(catalogos.Fechas);
        Assert.Empty(productos.Guardados);
        NadaSeGuardo();
    }

    [Fact]
    public async Task El_alta_con_claves_o_tasa_sin_vigencia_se_rechaza()
    {
        // El 0 % del catálogo falso solo es de IEPS.
        var datos = Crear.Laptop() with { ClaveProdServ = "99999999", ClaveUnidad = "ZZZ", Iva = IvaPorDefecto.Tasa0 };

        var error = Assert.IsType<ErrorDeValidacion>((await Alta(datos)).Error);

        Assert.Equal(["claveProdServ", "claveUnidad", "iva"], error.Errores.Keys.Order());
        Assert.Empty(productos.Guardados);
        NadaSeGuardo();
    }

    [Theory]
    [InlineData("02", IvaPorDefecto.Tasa16)]
    [InlineData("02", IvaPorDefecto.Tasa8)]
    [InlineData("02", IvaPorDefecto.Exento)]
    [InlineData("01", null)]
    public async Task Acepta_cada_combinacion_vigente(string objeto, IvaPorDefecto? iva)
    {
        var dto = (await Alta(Crear.Laptop() with { ObjetoImp = objeto, Iva = iva })).Valor;

        Assert.Equal((objeto, iva), (dto.ObjetoImp, dto.Iva));
    }

    [Fact]
    public async Task Editar_guarda_y_registra_antes_y_despues()
    {
        var producto = Guardado();

        var dto = (await Editar(producto.Id, Crear.Cambios("Tableta"))).Valor;

        Assert.Equal((producto.Id, "Tableta", "15999.90"), (dto.Id, dto.Descripcion, dto.PrecioUnitario));
        Assert.Equal(1, unidad.Guardados);
        Assert.Equal(
            new RegistroPedido("producto.editado", "producto", producto.Id, EnBitacora(), EnBitacora() with { Descripcion = "Tableta" }),
            Assert.Single(bitacora.Registros));
    }

    [Fact]
    public async Task RF_FIS_03_la_retencion_de_IVA_se_captura_se_registra_y_la_leen_los_demas_modulos()
    {
        var dto = (await Alta(Crear.Laptop() with { RetencionDeIva = RetencionDeIva.Autotransporte })).Valor;
        var editado = (await Editar(
            dto.Id, Crear.Cambios("Laptop") with { RetencionDeIva = RetencionDeIva.DosTercerasPartes })).Valor;

        Assert.Equal(
            (RetencionDeIva.Autotransporte, RetencionDeIva.DosTercerasPartes), (dto.RetencionDeIva, editado.RetencionDeIva));
        Assert.Equal(
            EnBitacora() with { RetencionDeIva = RetencionDeIva.DosTercerasPartes }, bitacora.Registros[1].Despues);
        var leido = Assert.Single(await new ConsultaProductos(productos).ObtenerAsync([dto.Id], default));
        Assert.Equal(RetencionDeIva.DosTercerasPartes, leido.RetencionDeIva);
    }

    [Fact]
    public async Task Editar_sin_cambios_no_guarda_ni_registra()
    {
        var producto = Guardado();

        Assert.Equal(producto.Id, (await Editar(producto.Id, Crear.Cambios())).Valor.Id);
        NadaSeGuardo();
    }

    [Fact]
    public async Task Editar_rechaza_datos_invalidos_y_claves_sin_vigencia_sin_cambiar_el_producto()
    {
        var producto = Guardado();

        Assert.IsType<ErrorDeValidacion>((await Editar(producto.Id, Crear.Cambios(""))).Error);
        Assert.IsType<ErrorDeValidacion>(
            (await Editar(producto.Id, Crear.Cambios("Otra") with { ClaveUnidad = "ZZZ" })).Error);

        Assert.Equal("Laptop", producto.Descripcion);
        NadaSeGuardo();
    }

    [Fact]
    public async Task Cambiar_el_precio_guarda_y_lo_registra_aparte()
    {
        var producto = Guardado();

        var dto = (await Precio(producto.Id, "14,500")).Valor;

        Assert.Equal((producto.Id, "Laptop", "14500.00"), (dto.Id, dto.Descripcion, dto.PrecioUnitario));
        Assert.Equal(1, unidad.Guardados);
        Assert.Equal(
            new RegistroPedido("producto.precio-cambiado", "producto", producto.Id, EnBitacora(), EnBitacora("14500.00")),
            Assert.Single(bitacora.Registros));
    }

    [Fact]
    public async Task El_mismo_precio_o_uno_invalido_no_guarda_ni_registra()
    {
        var producto = Guardado();

        Assert.Equal("15999.90", (await Precio(producto.Id, "15,999.9")).Valor.PrecioUnitario);
        var error = Assert.IsType<ErrorDeValidacion>((await Precio(producto.Id, "0")).Error);

        Assert.Equal(["precioUnitario"], error.Errores.Keys);
        Assert.Equal(15999.90m, producto.PrecioUnitario);
        NadaSeGuardo();
    }

    [Fact]
    public async Task La_baja_lo_quita_y_ya_no_se_puede_editar_ni_dar_de_baja()
    {
        var producto = Guardado();

        Assert.True((await Baja(producto.Id)).EsExito);

        Assert.False(producto.Activo);
        Assert.Equal(1, unidad.Guardados);
        Assert.Equal(
            new RegistroPedido("producto.desactivado", "producto", producto.Id, EnBitacora(), EnBitacora(activo: false)),
            Assert.Single(bitacora.Registros));
        Assert.Equal(NoExiste, (await Baja(producto.Id)).Error);
        Assert.Equal(NoExiste, (await Editar(producto.Id, Crear.Cambios())).Error);
        Assert.Equal(NoExiste, (await Precio(producto.Id, "1")).Error);
        Assert.Empty((await Listar()).Valor.Elementos);
    }

    [Fact]
    public async Task Un_error_al_guardar_se_propaga()
    {
        var conflicto = new ErrorDeConflicto("Otra persona lo cambió.");
        var producto = Guardado();

        Assert.Equal(conflicto, (await Alta(Crear.Laptop(), QueFalla(conflicto))).Error);
        Assert.Equal(conflicto, (await Editar(producto.Id, Crear.Cambios("Otra"), QueFalla(conflicto))).Error);
        Assert.Equal(conflicto, (await Precio(producto.Id, "1", QueFalla(conflicto))).Error);
        Assert.Equal(conflicto, (await Baja(producto.Id, QueFalla(conflicto))).Error);
    }

    [Fact]
    public async Task Lista_por_paginas_con_las_palabras_normalizadas()
    {
        Guardado();
        Guardado("Tableta");

        var pagina = (await Listar(" CÁMARA  web ", limite: 1)).Valor;

        Assert.Equal(["Laptop"], pagina.Elementos.Select(p => p.Descripcion));
        Assert.NotNull(pagina.SiguienteCursor);
        Assert.Equal(["camara", "web"], productos.PalabrasBuscadas);
    }

    [Fact]
    public async Task Rechaza_a_la_vez_una_busqueda_larga_y_un_cursor_invalido()
    {
        var error = Assert.IsType<ErrorDeValidacion>((await Listar(new string('a', 101), "no")).Error);

        Assert.Equal(["La búsqueda no puede pasar de 100 caracteres."], error.Errores["buscar"]);
        Assert.Equal(["buscar", "cursor"], error.Errores.Keys.Order());
        Assert.Null(productos.PalabrasBuscadas);
        Assert.True((await Listar(new string('a', 100))).EsExito);
    }

    [Fact]
    public async Task Los_demas_modulos_leen_tambien_los_dados_de_baja_con_su_precio_e_impuestos()
    {
        var (activo, baja) = (Guardado(), Guardado("Tableta"));
        baja.Desactivar();
        Guardado("Otro");

        var leidos = await new ConsultaProductos(productos).ObtenerAsync([activo.Id, baja.Id, Guid.NewGuid()], default);

        Assert.Equal([(activo.Id, true), (baja.Id, false)], leidos.Select(p => (p.Id, p.Activo)));
        var laptop = leidos[0];
        Assert.Equal(
            ("Laptop", "LAP-01", "43211503", "H87", 15999.90m, "02"),
            (laptop.Descripcion, laptop.NumeroIdentificacion, laptop.ClaveProdServ, laptop.ClaveUnidad,
                laptop.PrecioUnitario, laptop.ObjetoImp));
        Assert.Equal([new ImpuestoDeProducto(TipoDeImpuesto.Traslado, "002", "Tasa", 0.16m)], laptop.Impuestos);
    }
}
