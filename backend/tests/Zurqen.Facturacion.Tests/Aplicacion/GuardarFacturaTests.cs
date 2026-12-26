using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Dominio.Bitacora;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Tests.Soporte;
using Zurqen.Nucleo.Contratos.Folios;

namespace Zurqen.Facturacion.Tests.Aplicacion;

/// <summary>RF-FAC-01: crear, editar y eliminar borradores.</summary>
public sealed class GuardarFacturaTests
{
    private readonly Escenario e = new() { CambiaPrecios = true };

    private static IReadOnlyDictionary<string, string[]> Errores<T>(Resultado<T> resultado) =>
        Assert.IsType<ErrorDeValidacion>(resultado.Error).Errores;

    private async Task<Factura> Guardada(FacturaCapturada? datos = null)
    {
        Assert.True((await e.CrearAsync(datos ?? e.Captura())).EsExito);
        return e.Facturas.Guardadas[^1];
    }

    [Fact]
    public async Task Crea_un_borrador_con_sus_totales_y_lo_registra()
    {
        e.Emisor = Crear.EmisorEnResico;
        var servicio = Crear.Producto("Honorarios", 500m) with { RetencionDeIva = RetencionDeIva.DosTercerasPartes };
        e.Productos.Add(servicio);

        var dto = (await e.CrearAsync(e.Captura(
            new PartidaCapturada(e.Laptop.Id, "2.5", null), new PartidaCapturada(servicio.Id, "1", "1,000"))
            with { Observaciones = "Entregar en bodega" })).Valor;

        var factura = Assert.Single(e.Facturas.Guardadas);
        Assert.Equal((factura.Id, EstadoDeFactura.Borrador), (dto.Id, dto.Estado));
        Assert.Equal(new ElegidaDto(e.Matriz.Id, "Matriz"), dto.Sucursal);
        Assert.Equal(new ElegidaDto(e.Serie.Id, "F"), dto.Serie);
        Assert.Equal(new ClienteDeFacturaDto(e.Cliente.Id, "Aceros", "XYZ010101AB1", "ACEROS DEL NORTE"), dto.Cliente);
        Assert.Equal(("G03", "PUE", "03", "Entregar en bodega"), (dto.UsoCfdi, dto.MetodoPago, dto.FormaPago, dto.Observaciones));
        Assert.Equal(
            [
                new PartidaDto(e.Laptop.Id, "Laptop", "LAP-01", "2.5", "1000.00", "2500.00", null, "0.00"),
                new PartidaDto(servicio.Id, "Honorarios", "LAP-01", "1", "1000.00", "1000.00", null, "0.00"),
            ],
            dto.Partidas);
        Assert.Equal(("3500.00", "3909.58"), (dto.Totales.Subtotal, dto.Totales.Total));
        Assert.Equal([new TrasladoDto("002", "Tasa", "0.160000", "3500.00", "560.00")], dto.Totales.Traslados);
        Assert.Equal([new RetencionDto("001", "43.75"), new RetencionDto("002", "106.67")], dto.Totales.Retenciones);
        Assert.Empty(dto.Avisos);

        Assert.Equal(1, e.Unidad.Guardados);
        var registro = Assert.Single(e.Bitacora.Registros);
        Assert.Equal(
            (AccionesDeFacturacion.FacturaCreada, AccionesDeFacturacion.EntidadFactura, (Guid?)factura.Id, (object?)null),
            (registro.Accion, registro.Entidad, registro.EntidadId, registro.Antes));
        var despues = Assert.IsType<FacturaEnBitacora>(registro.Despues);
        Assert.Equal(
            ("Aceros", "XYZ010101AB1", "3500.00", "3909.58"), (despues.Cliente, despues.Rfc, despues.Subtotal, despues.Total));
        Assert.Equal(
            [
                "Traslado 002 Tasa 0.160000, Retencion 001 Tasa 0.012500",
                "Traslado 002 Tasa 0.160000, Retencion 001 Tasa 0.012500, Retencion 002 Tasa 0.106667",
            ],
            despues.Partidas.Select(p => p.Impuestos));
    }

    [Fact]
    public async Task Un_exento_no_lleva_tasa_ni_importe()
    {
        var libro = Crear.Producto("Libro", 100m, Crear.IvaExento);
        e.Productos.Add(libro);

        var dto = (await e.CrearAsync(e.Captura(new PartidaCapturada(libro.Id, "1", null)))).Valor;

        Assert.Equal([new TrasladoDto("002", "Exento", null, "100.00", null)], dto.Totales.Traslados);
        Assert.Equal(
            "Traslado 002 Exento",
            Assert.IsType<FacturaEnBitacora>(e.Bitacora.Registros[0].Despues).Partidas[0].Impuestos);
    }

    [Fact]
    public async Task Vacia_dice_todo_lo_que_falta_y_no_guarda()
    {
        var errores = Errores(await e.CrearAsync(new FacturaCapturada(null, null, null, null, null, null, null, null)));

        Assert.Equal(
            ["clienteId", "formaPago", "metodoPago", "partidas", "serieId", "sucursalId", "usoCfdi"], errores.Keys.Order());
        Assert.Equal(["Elige el cliente."], errores["clienteId"]);
        Assert.Equal(["Elige la sucursal que factura."], errores["sucursalId"]);
        Assert.Equal(["Elige la serie de folios."], errores["serieId"]);
        Assert.Equal(["Agrega al menos una partida."], errores["partidas"]);
        Assert.Empty(e.Facturas.Guardadas);
        Assert.Empty(e.Bitacora.Registros);
        Assert.Equal(0, e.Unidad.Guardados);
    }

    [Fact]
    public async Task No_admite_lo_que_no_existe_en_la_empresa()
    {
        var ajeno = Guid.CreateVersion7();

        var errores = Errores(await e.CrearAsync(
            e.Captura(new PartidaCapturada(ajeno, "1", null)) with { SucursalId = ajeno, SerieId = ajeno, ClienteId = ajeno }));

        Assert.Equal(["clienteId", "partidas.0.productoId", "serieId", "sucursalId"], errores.Keys.Order());
    }

    [Fact]
    public async Task No_admite_lo_que_ya_no_esta_activo()
    {
        e.Sucursales[0] = e.Matriz with { Activa = false };
        e.Series[0] = e.Serie with { Activa = false };
        e.Clientes[0] = e.Cliente with { Activo = false };
        e.Productos[0] = e.Laptop with { Activo = false };

        var errores = Errores(await e.CrearAsync(e.Captura()));

        Assert.Equal(["Matriz está desactivada. Elige otra sucursal."], errores["sucursalId"]);
        Assert.Equal(["La serie F está desactivada. Elige otra serie."], errores["serieId"]);
        Assert.Equal(["Aceros está dado de baja. Elige otro cliente."], errores["clienteId"]);
        Assert.Equal(["Laptop está dado de baja. Elige otro."], errores["partidas.0.productoId"]);
    }

    [Fact]
    public async Task La_serie_es_de_facturas_y_de_la_sucursal_elegida()
    {
        e.Series.Add(e.Serie with { Id = Guid.CreateVersion7(), Prefijo = "C", TipoDocumento = TipoDocumento.Cotizacion });
        e.Series.Add(e.Serie with { Id = Guid.CreateVersion7(), Prefijo = "N", SucursalId = Guid.CreateVersion7() });

        var deOtroTipo = Errores(await e.CrearAsync(e.Captura() with { SerieId = e.Series[1].Id }));
        var deOtraSucursal = Errores(await e.CrearAsync(e.Captura() with { SerieId = e.Series[2].Id }));
        var sinSucursal = Errores(await e.CrearAsync(e.Captura() with { SucursalId = null }));

        Assert.Equal(["La serie C no es de facturas. Elige otra serie."], deOtroTipo["serieId"]);
        Assert.Equal(["La serie N no es de Matriz. Elige otra serie."], deOtraSucursal["serieId"]);
        Assert.Equal(["sucursalId"], sinSucursal.Keys);
    }

    [Fact]
    public async Task El_publico_en_general_va_en_la_factura_global()
    {
        var publico = Crear.Cliente("Mostrador", Rfc.PublicoEnGeneral);
        e.Clientes.Add(publico);

        var errores = Errores(await e.CrearAsync(e.Captura() with { ClienteId = publico.Id }));

        Assert.Equal(
            ["Las ventas al público en general van en una factura global: hazla en Facturas › Factura global."], errores["clienteId"]);
    }

    [Fact]
    public async Task Si_no_se_pudo_guardar_regresa_el_error()
    {
        var error = new ErrorDeConflicto("No se guardó.");
        var guardada = await Guardada();
        e.Unidad = new UnidadDeTrabajoFalsa(error);

        Assert.Equal(error, (await e.CrearAsync(e.Captura())).Error);
        Assert.Equal(error, (await e.EditarAsync(guardada.Id, e.Captura() with { FormaPago = "01" })).Error);
        Assert.Equal(
            error,
            (await new EliminarFacturaManejador(e.Facturas, e.Bitacora, e.Unidad)
                .ManejarAsync(new EliminarFactura(guardada.Id), default)).Error);
    }

    [Fact]
    public async Task Editar_reemplaza_y_registra_antes_y_despues()
    {
        var factura = await Guardada();

        var dto = (await e.EditarAsync(
            factura.Id, e.Captura(new PartidaCapturada(e.Laptop.Id, "3", null)) with { MetodoPago = "PPD", FormaPago = "99" })).Valor;

        Assert.Equal((factura.Id, "PPD", "99", "3480.00"), (dto.Id, dto.MetodoPago, dto.FormaPago, dto.Totales.Total));
        Assert.Equal(2, e.Unidad.Guardados);
        var registro = e.Bitacora.Registros[1];
        Assert.Equal(
            (AccionesDeFacturacion.FacturaEditada, AccionesDeFacturacion.EntidadFactura, (Guid?)factura.Id),
            (registro.Accion, registro.Entidad, registro.EntidadId));
        Assert.Equal("1160.00", Assert.IsType<FacturaEnBitacora>(registro.Antes).Total);
        Assert.Equal("3480.00", Assert.IsType<FacturaEnBitacora>(registro.Despues).Total);
    }

    [Fact]
    public async Task Guardar_sin_cambios_no_escribe_ni_registra()
    {
        var factura = await Guardada();

        Assert.True((await e.EditarAsync(factura.Id, e.Captura())).EsExito);

        Assert.Equal(1, e.Unidad.Guardados);
        Assert.Single(e.Bitacora.Registros);
    }

    [Fact]
    public async Task Cualquier_dato_distinto_cuenta_como_cambio()
    {
        var norte = e.Matriz with { Id = Guid.CreateVersion7(), Nombre = "Norte" };
        var serieDelNorte = e.Serie with { Id = Guid.CreateVersion7(), SucursalId = norte.Id };
        var otraSerie = e.Serie with { Id = Guid.CreateVersion7(), Prefijo = "G" };
        var otroCliente = e.Cliente with { Id = Guid.CreateVersion7() };
        e.Sucursales.Add(norte);
        e.Series.AddRange([serieDelNorte, otraSerie]);
        e.Clientes.Add(otroCliente);
        FacturaCapturada[] cambios =
        [
            e.Captura() with { SucursalId = norte.Id, SerieId = serieDelNorte.Id },
            e.Captura() with { SerieId = otraSerie.Id },
            e.Captura() with { ClienteId = otroCliente.Id },
            e.Captura() with { UsoCfdi = "G01" },
            e.Captura() with { MetodoPago = "PPD" },
            e.Captura() with { FormaPago = "01" },
            e.Captura() with { Observaciones = "Urgente" },
            e.Captura(new PartidaCapturada(e.Laptop.Id, "2", "500")),
        ];

        foreach (var cambio in cambios)
        {
            var factura = await Guardada();
            var antes = e.Bitacora.Registros.Count;
            Assert.True((await e.EditarAsync(factura.Id, cambio)).EsExito);
            Assert.Equal(antes + 1, e.Bitacora.Registros.Count);
        }
    }

    [Fact]
    public async Task Al_editar_se_actualiza_la_copia_del_cliente_y_del_producto()
    {
        var factura = await Guardada();
        e.Clientes[0] = e.Cliente with { DatosFiscales = e.Cliente.DatosFiscales! with { NombreFiscal = "ACEROS NUEVOS" } };
        e.Cambiar(e.Laptop with { Descripcion = "Laptop 2027" });

        var dto = (await e.EditarAsync(factura.Id, e.Captura())).Valor;

        Assert.Equal("ACEROS NUEVOS", dto.Cliente.NombreFiscal);
        Assert.Equal("Laptop 2027", dto.Partidas[0].Descripcion);
        Assert.Empty(dto.Avisos);
        Assert.Equal(2, e.Bitacora.Registros.Count);
    }

    [Fact]
    public async Task Un_borrador_conserva_lo_que_se_dio_de_baja_despues_y_lo_avisa()
    {
        var factura = await Guardada();
        e.Sucursales[0] = e.Matriz with { Activa = false };
        e.Series[0] = e.Serie with { Activa = false };
        e.Clientes[0] = e.Cliente with { Activo = false };
        e.Productos[0] = e.Laptop with { Activo = false };

        var dto = (await e.EditarAsync(factura.Id, e.Captura() with { Observaciones = "Otra" })).Valor;

        Assert.Equal(
            [
                "Aceros está dado de baja. Elige otro cliente.",
                "La sucursal Matriz está desactivada. Elige otra.",
                "La serie F está desactivada. Elige otra.",
                "Laptop está dado de baja. Quita esa partida o elige otro producto.",
            ],
            dto.Avisos);
    }

    [Fact]
    public async Task Al_editar_tampoco_se_elige_algo_nuevo_dado_de_baja()
    {
        var factura = await Guardada();
        var sucursal = e.Matriz with { Id = Guid.CreateVersion7(), Activa = false };
        var serie = e.Serie with { Id = Guid.CreateVersion7(), SucursalId = sucursal.Id, Activa = false };
        var cliente = e.Cliente with { Id = Guid.CreateVersion7(), Activo = false };
        var producto = e.Laptop with { Id = Guid.CreateVersion7(), Activo = false };
        e.Sucursales.Add(sucursal);
        e.Series.Add(serie);
        e.Clientes.Add(cliente);
        e.Productos.Add(producto);

        var errores = Errores(await e.EditarAsync(factura.Id, e.Captura(new PartidaCapturada(producto.Id, "1", null)) with
        {
            SucursalId = sucursal.Id, SerieId = serie.Id, ClienteId = cliente.Id,
        }));

        Assert.Equal(["clienteId", "partidas.0.productoId", "serieId", "sucursalId"], errores.Keys.Order());
        Assert.Equal(1, e.Unidad.Guardados);
    }

    [Fact]
    public async Task Eliminar_lo_borra_y_deja_como_era_en_la_bitacora()
    {
        var factura = await Guardada();

        var resultado = await new EliminarFacturaManejador(e.Facturas, e.Bitacora, e.Unidad)
            .ManejarAsync(new EliminarFactura(factura.Id), default);

        Assert.True(resultado.EsExito);
        Assert.Empty(e.Facturas.Guardadas);
        Assert.Equal(2, e.Unidad.Guardados);
        Assert.Equal(
            new RegistroPedido(
                AccionesDeFacturacion.FacturaEliminada,
                AccionesDeFacturacion.EntidadFactura,
                factura.Id,
                FacturaEnBitacora.De(factura),
                null),
            e.Bitacora.Registros[1]);
    }

    [Fact]
    public async Task Una_factura_que_no_existe_es_404()
    {
        var id = Guid.CreateVersion7();
        Error?[] errores =
        [
            (await e.ObtenerAsync(id)).Error,
            (await e.EditarAsync(id, e.Captura())).Error,
            (await new EliminarFacturaManejador(e.Facturas, e.Bitacora, e.Unidad)
                .ManejarAsync(new EliminarFactura(id), default)).Error,
        ];

        Assert.All(errores, error => Assert.Equal("La factura no existe.", Assert.IsType<ErrorNoEncontrado>(error).Mensaje));
        Assert.Empty(e.Bitacora.Registros);
    }
}
