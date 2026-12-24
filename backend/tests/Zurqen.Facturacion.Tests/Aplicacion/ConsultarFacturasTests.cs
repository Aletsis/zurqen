using Zurqen.Comercial.Contratos.Clientes;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Dominio.Facturas;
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
