using Zurqen.Comercial.Contratos.Clientes;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Tests.Soporte;
using Zurqen.Nucleo.Contratos.Folios;

namespace Zurqen.Facturacion.Tests.Aplicacion;

/// <summary>RF-FAC-01: el listado, las opciones para capturar y lo que impediría timbrar.</summary>
public sealed class ConsultarFacturasTests
{
    private readonly Escenario e = new();

    private async Task<IReadOnlyList<string>> Avisos()
    {
        var id = (await e.CrearAsync(e.Captura())).Valor.Id;
        return (await e.ObtenerAsync(id)).Valor.Avisos;
    }

    [Fact]
    public async Task Lista_lo_necesario_para_reconocer_cada_factura()
    {
        var factura = Crear.Emitida();
        var sinDatos = Crear.Factura(new ClienteDeEmpresa(Guid.CreateVersion7(), "Prospecto", null, null, true));
        e.Facturas.Guardadas.AddRange([factura, sinDatos]);
        var manejador = new ListarFacturasManejador(e.Facturas);

        var pagina = (await manejador.ManejarAsync(new ListarFacturas("Aceros  Ñandú", null, null), default)).Valor;
        var primera = (await manejador.ManejarAsync(new ListarFacturas(null, null, 1), default)).Valor;

        Assert.Equal(
            [
                new FacturaDeListaDto(
                    factura.Id, EstadoDeFactura.PorTimbrar, "F12", factura.CreadoEn, "Aceros", "XYZ010101AB1", "PUE", "1160.00"),
                new FacturaDeListaDto(
                    sinDatos.Id, EstadoDeFactura.Borrador, null, sinDatos.CreadoEn, "Prospecto", null, "PUE", "1160.00"),
            ],
            pagina.Elementos);
        Assert.Null(pagina.SiguienteCursor);
        Assert.Equal([factura.Id], primera.Elementos.Select(f => f.Id));
        Assert.NotNull(primera.SiguienteCursor);
    }

    [Fact]
    public async Task Busca_sin_acentos_y_hasta_100_caracteres()
    {
        var manejador = new ListarFacturasManejador(e.Facturas);

        Assert.True((await manejador.ManejarAsync(new ListarFacturas("Ferretería Ñu", null, null), default)).EsExito);
        Assert.Equal(["ferreteria", "nu"], e.Facturas.PalabrasBuscadas);
        Assert.False(e.Facturas.SoloPorAtender);
        await manejador.ManejarAsync(new ListarFacturas(null, null, null, true), default);
        Assert.True(e.Facturas.SoloPorAtender);
        Assert.True((await manejador.ManejarAsync(new ListarFacturas(new string('a', 100), null, null), default)).EsExito);
        var error = Assert.IsType<ErrorDeValidacion>(
            (await manejador.ManejarAsync(new ListarFacturas(new string('a', 101), "malo", null), default)).Error);
        Assert.Equal(["buscar", "cursor"], error.Errores.Keys.Order());
        Assert.Equal(["La búsqueda no puede pasar de 100 caracteres."], error.Errores["buscar"]);
    }

    [Fact]
    public async Task Las_opciones_son_las_sucursales_activas_con_sus_series_de_facturas()
    {
        var norte = e.Matriz with { Id = Guid.CreateVersion7(), Nombre = "Norte" };
        var cerrada = e.Matriz with { Id = Guid.CreateVersion7(), Activa = false };
        var segunda = e.Serie with { Id = Guid.CreateVersion7(), Prefijo = "G", Predeterminada = false };
        e.Sucursales.AddRange([norte, cerrada]);
        e.Series.AddRange(
        [
            segunda,
            e.Serie with { Id = Guid.CreateVersion7(), Activa = false },
            e.Serie with { Id = Guid.CreateVersion7(), TipoDocumento = TipoDocumento.Cotizacion },
        ]);

        var opciones = (await new ObtenerOpcionesDeFacturaManejador(e, e)
            .ManejarAsync(new ObtenerOpcionesDeFactura(), default)).Valor;

        Assert.Equal(["Matriz", "Norte"], opciones.Select(s => s.Nombre));
        Assert.Equal(e.Matriz.Id, opciones[0].Id);
        Assert.Equal(
            [new SerieParaFacturarDto(e.Serie.Id, "F", true), new SerieParaFacturarDto(segunda.Id, "G", false)],
            opciones[0].Series);
        Assert.Empty(opciones[1].Series);
    }

    [Fact]
    public async Task RF_FIS_05_revisa_con_el_estimulo_fronterizo_de_la_empresa()
    {
        e.Emisor = e.Emisor with { EstimuloFronterizo = EstimuloFronterizo.Norte };
        await Avisos();

        Assert.Equal(EstimuloFronterizo.Norte, e.Revisado!.Emisor.EstimuloFronterizo);
    }

    [Fact]
    public async Task Revisa_las_reglas_del_SAT_con_la_copia_guardada_y_la_fecha_de_Mexico()
    {
        Assert.Empty(await Avisos());

        var revisado = e.Revisado!;
        Assert.Equal(new DateOnly(2026, 12, 21), revisado.Fecha);
        Assert.Equal(("ABC010101AB1", "601", "64000"),
            (revisado.Emisor.Rfc.Valor, revisado.Emisor.RegimenFiscal, revisado.Emisor.CodigoPostal));
        Assert.Equal(("XYZ010101AB1", "601", "64000", "G03"),
            (revisado.Receptor.Rfc.Valor, revisado.Receptor.RegimenFiscal, revisado.Receptor.CodigoPostal, revisado.Receptor.UsoCfdi));
        Assert.Equal(("PUE", "03"), (revisado.MetodoPago, revisado.FormaPago));
        var partida = Assert.Single(revisado.Partidas);
        Assert.Equal(("43211503", "H87", "02"), (partida.ClaveProdServ, partida.ClaveUnidad, partida.ObjetoImp));
        Assert.Single(partida.Traslados);
        Assert.Empty(partida.Retenciones);
    }

    [Theory]
    [InlineData("partidas.0.claveUnidad", "Partida 1 (Laptop): No vigente.")]
    [InlineData("emisor.codigoPostal", "Sucursal Matriz: No vigente.")]
    [InlineData("emisor.regimenFiscal", "Datos fiscales de la empresa: No vigente.")]
    [InlineData("receptor.codigoPostal", "Datos fiscales de Aceros: No vigente.")]
    [InlineData("receptor.usoCfdi", "No vigente.")]
    [InlineData("formaPago", "No vigente.")]
    public async Task Cada_regla_incumplida_dice_donde_corregirla(string campo, string aviso)
    {
        e.ErrorDeLasReglas = ErrorDeValidacion.EnCampo(campo, "No vigente.");

        Assert.Equal([aviso], await Avisos());
    }

    [Fact]
    public async Task Avisa_que_falta_el_CSD()
    {
        e.ErrorDelCsd = new ErrorDeRegla("La empresa no tiene CSD.");

        Assert.Equal(["La empresa no tiene CSD."], await Avisos());
    }

    [Fact]
    public async Task RF_FAC_10_avisa_que_falta_el_PAC_o_que_ya_no_esta_disponible()
    {
        e.Cuentas.Guardadas.Clear();
        var id = (await e.CrearAsync(e.Captura())).Valor.Id;
        var sinPac = (await e.ObtenerAsync(id)).Valor;
        Assert.Equal(["Falta configurar el PAC con el que se timbra. Hazlo en Configuración › PAC."], sinPac.Avisos);
        Assert.Null(sinPac.Pac);

        e.Cuentas.Agregar(Crear.Cuenta(proveedor: "Retirado"));
        var retirado = (await e.ObtenerAsync(id)).Valor;
        Assert.Equal(["Retirado ya no está disponible en este servidor. Elige otro en Configuración › PAC."], retirado.Avisos);
        Assert.Equal(new PacDeFacturaDto("Retirado", AmbienteDelPac.Pruebas), retirado.Pac);
    }

    [Fact]
    public async Task Un_borrador_dice_con_que_PAC_se_timbraria_aunque_la_cuenta_este_detenida()
    {
        e.Cuentas.Guardadas[0].Pausar("Sin timbres.", Escenario.Ahora);

        var dto = (await e.CrearAsync(e.Captura())).Valor;

        Assert.Empty(dto.Avisos);
        Assert.Equal(new PacDeFacturaDto("PAC simulado", AmbienteDelPac.Pruebas), dto.Pac);
        Assert.Equal((null, null, null, false), (dto.Timbre, dto.Seguimiento, dto.MotivoDeDescarte, dto.PuedeCorregirse));
    }

    [Fact]
    public async Task RF_FAC_04_dice_como_va_el_timbrado_con_la_cuenta_que_tenia()
    {
        var id = (await e.CrearAsync(e.Captura())).Valor.Id;
        var ahora = Escenario.Ahora;
        var emitida = (await e.EmitirAsync(id)).Valor;
        Assert.Equal(new SeguimientoDto(null, null, 0, ahora, ahora.AddHours(72), null), emitida.Seguimiento);

        // Cambiar de PAC no toca lo que ya estaba por timbrar.
        e.Cuentas.Guardadas[0].Pausar("Sin timbres.", ahora);
        e.Cuentas.Guardadas[0].Desactivar();
        e.Cuentas.Agregar(Crear.Cuenta(proveedor: "Falso"));
        var factura = e.Facturas.Guardadas[0];
        factura.IniciarIntento(ahora);
        factura.AplazarIntento("No contestó.", ahora);
        var dto = (await e.ObtenerAsync(id)).Valor;
        Assert.Equal(
            new SeguimientoDto(null, "No contestó.", 1, ahora.AddSeconds(30), ahora.AddHours(72), "Sin timbres."), dto.Seguimiento);
        Assert.Equal("PAC simulado", dto.Pac!.Nombre);

        // Rechazada, se timbraría con el PAC de hoy.
        factura.Rechazar("CFDI40148", "Código postal.");
        e.Clientes[0] = e.Cliente with { DatosFiscales = e.Cliente.DatosFiscales! with { CodigoPostal = "06600" } };
        e.Series[0] = e.Serie with { Activa = false };
        e.Sucursales[0] = e.Matriz with { Activa = false };
        dto = (await e.ObtenerAsync(id)).Valor;
        Assert.Equal(
            new SeguimientoDto("CFDI40148", "Código postal.", 1, null, ahora.AddHours(72), null), dto.Seguimiento);
        Assert.Equal(("PAC Falso", true), (dto.Pac!.Nombre, dto.PuedeCorregirse));
        // Su serie y su sucursal ya no se pueden elegir, así que no estorban.
        Assert.Equal(
            ["Los datos fiscales de Aceros cambiaron. Oprime Corregir y guárdala otra vez para usar los datos nuevos."], dto.Avisos);
    }

    [Fact]
    public async Task Timbrada_lleva_su_folio_fiscal()
    {
        var id = (await e.CrearAsync(e.Captura())).Valor.Id;
        await e.EmitirAsync(id);
        e.Facturas.Guardadas[0].Timbrar();
        e.Facturas.Timbre = new TimbreDto(Guid.CreateVersion7(), new DateTime(2027, 1, 5, 10, 0, 0));

        var dto = (await e.ObtenerAsync(id)).Valor;

        Assert.Equal((EstadoDeFactura.Timbrada, e.Facturas.Timbre, null), (dto.Estado, dto.Timbre, dto.Seguimiento));
        Assert.Empty(dto.Avisos);
    }

    [Fact]
    public async Task Sin_datos_fiscales_lo_avisa_y_no_revisa_las_reglas()
    {
        e.Clientes[0] = e.Cliente with { DatosFiscales = null };

        Assert.Equal(["Aceros no tiene datos fiscales. Captúralos en Comercial › Clientes."], await Avisos());
        Assert.Null(e.Revisado);
    }

    [Fact]
    public async Task Avisa_si_el_cliente_o_el_producto_cambiaron_despues_de_guardar()
    {
        var id = (await e.CrearAsync(e.Captura())).Valor.Id;
        e.Clientes[0] = e.Cliente with { DatosFiscales = e.Cliente.DatosFiscales! with { CodigoPostal = "06600" } };
        e.Cambiar(e.Laptop with { ClaveUnidad = "E48" });

        var dto = (await e.ObtenerAsync(id)).Valor;

        Assert.Equal(
            [
                "Los datos fiscales de Aceros cambiaron. Guarda otra vez el borrador para usar los datos nuevos.",
                "Los datos de Laptop cambiaron en el catálogo. Guarda otra vez el borrador para usar los datos nuevos.",
            ],
            dto.Avisos);
    }

    [Fact]
    public async Task Avisa_si_el_cliente_ya_tiene_datos_fiscales_y_el_borrador_no()
    {
        e.Clientes[0] = e.Cliente with { DatosFiscales = null };
        var id = (await e.CrearAsync(e.Captura())).Valor.Id;
        e.Clientes[0] = e.Cliente;

        Assert.Equal(
            ["Los datos fiscales de Aceros cambiaron. Guarda otra vez el borrador para usar los datos nuevos."],
            (await e.ObtenerAsync(id)).Valor.Avisos);
    }

    [Fact]
    public async Task Un_precio_nuevo_en_el_catalogo_no_es_un_aviso()
    {
        var id = (await e.CrearAsync(e.Captura(
            new PartidaCapturada(e.Laptop.Id, "1", null), new PartidaCapturada(e.Laptop.Id, "2", null)))).Valor.Id;
        e.Cambiar(e.Laptop with { PrecioUnitario = 1m });

        var dto = (await e.ObtenerAsync(id)).Valor;

        Assert.Empty(dto.Avisos);
        Assert.Equal(["1000.00", "1000.00"], dto.Partidas.Select(p => p.ValorUnitario));
    }
}
