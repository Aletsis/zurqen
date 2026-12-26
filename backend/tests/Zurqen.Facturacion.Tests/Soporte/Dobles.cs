using Zurqen.Comercial.Contratos.Clientes;
using Zurqen.Comercial.Contratos.Permisos;
using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Facturacion.Aplicacion.Archivos;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Aplicacion.Textos;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Dominio.Textos;
using Zurqen.Facturacion.Infraestructura.Pac;
using Zurqen.Facturacion.Infraestructura.Pac.Facturama;
using Zurqen.Fiscal.Contratos.Cfdi;
using Zurqen.Fiscal.Dominio.Impuestos;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Contratos.Certificados;
using Zurqen.Nucleo.Contratos.Empresas;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Contratos.Sucursales;

namespace Zurqen.Facturacion.Tests.Soporte;

/// <summary>
/// Lo que Facturación lee de los demás módulos, en memoria: una sucursal con su serie, un cliente y una laptop, todo listo para
/// facturar. Cada prueba cambia lo que necesita.
/// </summary>
internal sealed class Escenario
    : IConsultaEmpresa, IConsultaSucursales, IConsultaSeries, IConsultaCertificados, IConsultaClientes, IConsultaProductos,
        IPermisosDeLaSesion, IReglasDelCfdi, IHoraDeExpedicion, IFoliador, ISelladorConCsd
{
    /// <summary>Todavía 21 de diciembre en México.</summary>
    public static readonly DateTimeOffset Ahora = new(2026, 12, 22, 3, 0, 0, TimeSpan.Zero);

    public Escenario()
    {
        Matriz = new SucursalDeEmpresa(Guid.CreateVersion7(), "MATRIZ", "Matriz", "64000", true);
        Serie = new SerieDeEmpresa(Guid.CreateVersion7(), Matriz.Id, TipoDocumento.Factura, "F", true, true);
        Cliente = Crear.Cliente();
        Laptop = Crear.Producto();
        Sucursales = [Matriz];
        Series = [Serie];
        Clientes = [Cliente];
        Productos = [Laptop];
        Partidas = new PreparacionDePartidas(this, new CalculadoraDeImpuestos(), this, this);
        Preparacion = new PreparacionDeFactura(this, this, this, Partidas);
        PreparacionGlobal = new PreparacionDeFacturaGlobal(this, this, Facturas, new CalculadoraDeImpuestos());
        Cuentas.Agregar(Crear.Cuenta());
        Presentacion = new PresentacionDeFactura(
            this, this, this, this, this, this, this, this, Facturas, Cuentas, Pacs, new RelojFijo(Ahora));
    }

    public SucursalDeEmpresa Matriz { get; }

    public SerieDeEmpresa Serie { get; }

    public ClienteDeEmpresa Cliente { get; }

    public ProductoDeEmpresa Laptop { get; }

    public List<SucursalDeEmpresa> Sucursales { get; }

    public List<SerieDeEmpresa> Series { get; }

    public List<ClienteDeEmpresa> Clientes { get; }

    public List<ProductoDeEmpresa> Productos { get; }

    /// <summary>Una persona moral, a la que nadie le retiene.</summary>
    public EmisorDeEmpresa Emisor { get; set; } = new(Rfc.Crear("ABC010101AB1").Valor, "ABC", "601");

    public bool CambiaPrecios { get; set; }

    public ErrorDeRegla? ErrorDelCsd { get; set; }

    public ErrorDeValidacion? ErrorDeLasReglas { get; set; }

    public DatosDelCfdi? Revisado { get; private set; }

    /// <summary>null: el código postal no está en el catálogo.</summary>
    public DateTime? Hora { get; set; } = new(2026, 12, 21, 20, 59, 59);

    public string? HoraPedidaDe { get; private set; }

    public Error? ErrorDelFolio { get; set; }

    public long FoliosTomados { get; private set; }

    public ErrorDeRegla? ErrorDelSello { get; set; }

    /// <summary>Lo que se firmó.</summary>
    public string? Cadena { get; private set; }

    public ReglasFalsasDelXml ReglasDelXml { get; } = new();

    public PreparacionDePartidas Partidas { get; }

    public PreparacionDeFactura Preparacion { get; }

    public PresentacionDeFactura Presentacion { get; }

    public PreparacionDeFacturaGlobal PreparacionGlobal { get; }

    private GuardadoDeFactura Guardado => new(Facturas, Presentacion, Bitacora, Unidad);

    public FacturasEnMemoria Facturas { get; } = new();

    /// <summary>Con una en el PAC simulado.</summary>
    public CuentasDePacEnMemoria Cuentas { get; } = new();

    public ProveedoresDePac Pacs { get; } =
        Proveedores.De("Development", false, new PacSimulado(TimeProvider.System), new PacFalso(), new PacFacturama(new FacturamaDeMentira()));

    public BitacoraEnMemoria Bitacora { get; } = new();

    public LogotipoDeEmpresa? Logotipo { get; set; }

    public ArchivosEnMemoria Archivos { get; } = new();

    public TextosEnMemoria Textos { get; } = new();

    public UnidadDeTrabajoFalsa Unidad { get; set; } = new();

    /// <summary>Una laptop de contado para el cliente, como se captura.</summary>
    public FacturaCapturada Captura(params PartidaCapturada[] partidas) =>
        new(
            Matriz.Id,
            Serie.Id,
            Cliente.Id,
            "G03",
            "PUE",
            "03",
            null,
            partidas.Length == 0 ? [new PartidaCapturada(Laptop.Id, "1", null)] : partidas);

    public Task<Resultado<FacturaDto>> CrearAsync(FacturaCapturada datos) =>
        new CrearFacturaManejador(Preparacion, Guardado)
            .ManejarAsync(new CrearFactura(datos), default);

    public Task<Resultado<FacturaDto>> EditarAsync(Guid id, FacturaCapturada datos) =>
        new EditarFacturaManejador(Preparacion, Guardado)
            .ManejarAsync(new EditarFactura(id, datos), default);

    /// <summary>Las ventas de diciembre en la matriz, como se capturan.</summary>
    public FacturaGlobalCapturada CapturaGlobal(params VentaCapturada?[] ventas) =>
        new(
            Matriz.Id,
            Serie.Id,
            Periodicidad.Mensual,
            12,
            2026,
            "01",
            null,
            ventas.Length == 0 ? [new VentaCapturada("T-1", "116", IvaDeVenta.Tasa16)] : ventas);

    public Task<Resultado<FacturaDto>> CrearGlobalAsync(FacturaGlobalCapturada datos) =>
        new CrearFacturaGlobalManejador(PreparacionGlobal, Guardado).ManejarAsync(new CrearFacturaGlobal(datos), default);

    public Task<Resultado<FacturaDto>> EditarGlobalAsync(Guid id, FacturaGlobalCapturada datos) =>
        new EditarFacturaGlobalManejador(PreparacionGlobal, Guardado).ManejarAsync(new EditarFacturaGlobal(id, datos), default);

    public Task<Resultado<FacturaDto>> DescartarAsync(Guid id) =>
        new DescartarFacturaManejador(Facturas, Presentacion, Bitacora, Unidad).ManejarAsync(new DescartarFactura(id, "Ya no"), default);

    public Task<Resultado<FacturaDto>> EmitirAsync(Guid id, string? clave = "clave-1") =>
        new EmitirFacturaManejador(
            Facturas, Cuentas, Pacs, Presentacion, this, this, this, this, this, ReglasDelXml, Archivos, Textos, Bitacora, Unidad,
            new RelojFijo(Ahora))
            .ManejarAsync(new EmitirFactura(id, clave), default);

    public Task<Resultado<SinContenido>> EliminarAsync(Guid id) =>
        new EliminarFacturaManejador(Facturas, Bitacora, Unidad).ManejarAsync(new EliminarFactura(id), default);

    public Task<Resultado<FacturaDto>> ObtenerAsync(Guid id) =>
        new ObtenerFacturaManejador(Facturas, Presentacion).ManejarAsync(new ObtenerFactura(id), default);

    public Task<Resultado<FacturaCalculadaDto>> CalcularAsync(Guid? facturaId, params PartidaCapturada?[]? partidas) =>
        new CalcularFacturaManejador(Facturas, this, Partidas).ManejarAsync(new CalcularFactura(facturaId, partidas), default);

    /// <summary>Con el cliente, del que dependen las retenciones.</summary>
    public async Task<FacturaCalculadaDto> CalcularParaAsync(Guid? clienteId, bool quitarIsr, params PartidaCapturada[] partidas) =>
        (await new CalcularFacturaManejador(Facturas, this, Partidas)
            .ManejarAsync(new CalcularFactura(null, partidas, clienteId, quitarIsr), default)).Valor;

    /// <summary>Cambia una fila por otra con el mismo id.</summary>
    public void Cambiar(ProductoDeEmpresa nuevo) => Productos[Productos.FindIndex(p => p.Id == nuevo.Id)] = nuevo;

    Task<EmisorDeEmpresa> IConsultaEmpresa.ObtenerEmisorAsync(CancellationToken ct) =>
        Task.FromResult(Emisor);

    Task<LogotipoDeEmpresa?> IConsultaEmpresa.ObtenerLogotipoAsync(CancellationToken ct) => Task.FromResult(Logotipo);

    Task<SucursalDeEmpresa?> IConsultaSucursales.ObtenerAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Sucursales.SingleOrDefault(s => s.Id == id));

    Task<IReadOnlyList<SucursalDeEmpresa>> IConsultaSucursales.ListarActivasAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<SucursalDeEmpresa>>([.. Sucursales.Where(s => s.Activa)]);

    Task<SerieDeEmpresa?> IConsultaSeries.ObtenerAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Series.SingleOrDefault(s => s.Id == id));

    Task<IReadOnlyList<SerieDeEmpresa>> IConsultaSeries.ListarActivasAsync(TipoDocumento tipo, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<SerieDeEmpresa>>([.. Series.Where(s => s.Activa && s.TipoDocumento == tipo)]);

    Task<ErrorDeRegla?> IConsultaCertificados.RevisarCsdAsync(CancellationToken ct) => Task.FromResult(ErrorDelCsd);

    Task<ClienteDeEmpresa?> IConsultaClientes.ObtenerAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Clientes.SingleOrDefault(c => c.Id == id));

    Task<IReadOnlyList<DireccionDeClienteDeEmpresa>> IConsultaClientes.ListarDireccionesAsync(
        Guid clienteId, CancellationToken ct) => throw new NotSupportedException();

    Task<IReadOnlyList<ProductoDeEmpresa>> IConsultaProductos.ObtenerAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ProductoDeEmpresa>>([.. Productos.Where(p => ids.Contains(p.Id))]);

    Task<bool> IPermisosDeLaSesion.PuedeAsync(Permiso permiso, CancellationToken ct) =>
        Task.FromResult(CambiaPrecios && permiso == Permiso.De(PermisoComercial.CambiarPrecios));

    Task<ErrorDeValidacion?> IReglasDelCfdi.RevisarAsync(DatosDelCfdi datos, CancellationToken ct)
    {
        Revisado = datos;
        return Task.FromResult(ErrorDeLasReglas);
    }

    Task<DateTime?> IHoraDeExpedicion.AhoraAsync(string codigoPostal, CancellationToken ct)
    {
        HoraPedidaDe = codigoPostal;
        return Task.FromResult(Hora);
    }

    Task<Resultado<FolioTomado>> IFoliador.TomarSiguienteAsync(Guid serieId, TipoDocumento tipoDocumento, CancellationToken ct)
    {
        Assert.Equal((Serie.Id, TipoDocumento.Factura), (serieId, tipoDocumento));
        return Task.FromResult<Resultado<FolioTomado>>(
            ErrorDelFolio is { } error ? error : new FolioTomado(serieId, Matriz.Id, "F", ++FoliosTomados));
    }

    Task<Resultado<SelloDeCsd>> ISelladorConCsd.SellarAsync(Func<string, string> cadenaOriginal, CancellationToken ct)
    {
        if (ErrorDelSello is { } error)
        {
            return Task.FromResult<Resultado<SelloDeCsd>>(error);
        }

        Cadena = cadenaOriginal("30001000000500003416");
        return Task.FromResult<Resultado<SelloDeCsd>>(new SelloDeCsd("30001000000500003416", "Q0VS", "U0VMTE8="));
    }
}

internal sealed class FacturasEnMemoria : IFacturasRepositorio
{
    public List<Factura> Guardadas { get; } = [];

    public IReadOnlyList<string>? PalabrasBuscadas { get; private set; }

    public bool? SoloPorAtender { get; private set; }

    public Task<Factura?> ObtenerAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Guardadas.SingleOrDefault(f => f.Id == id));

    public Task<Factura?> ObtenerParaCambiarAsync(Guid id, CancellationToken ct) => ObtenerAsync(id, ct);

    public Task<IReadOnlyList<Factura>> ListarAsync(
        IReadOnlyList<string> palabras, bool porAtender, SolicitudDePagina pagina, CancellationToken ct)
    {
        (PalabrasBuscadas, SoloPorAtender) = (palabras, porAtender);
        return Task.FromResult<IReadOnlyList<Factura>>([.. Guardadas.Take(pagina.CantidadALeer)]);
    }

    public List<Comprobante> Comprobantes { get; } = [];

    public TimbreDto? Timbre { get; set; }

    public Task<TimbreDto?> ObtenerTimbreAsync(Guid facturaId, CancellationToken ct) => Task.FromResult(Timbre);

    public Dictionary<Guid, FacturaTimbrada> Timbradas { get; } = [];

    public Task<FacturaTimbrada?> ObtenerTimbradaAsync(Guid facturaId, CancellationToken ct) =>
        Task.FromResult(Timbradas.GetValueOrDefault(facturaId));

    public Task<IReadOnlyDictionary<string, string?>> BuscarVentasApartadasAsync(
        Guid sucursalId, IReadOnlyCollection<string> folios, Guid? excepto, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<string, string?>>(Guardadas
            .Where(f => f.Id != excepto)
            .SelectMany(f => f.VentasApartadas, (f, v) => (Factura: f, Venta: v))
            .Where(x => x.Venta.SucursalId == sucursalId && folios.Contains(x.Venta.Folio))
            .ToDictionary(x => x.Venta.Folio, x => x.Factura.Emision?.FolioCompleto));

    public void Agregar(Factura factura) => Guardadas.Add(factura);

    public void Agregar(Comprobante comprobante) => Comprobantes.Add(comprobante);

    public void Eliminar(Factura factura) => Guardadas.Remove(factura);
}

internal sealed record RegistroPedido(string Accion, string Entidad, Guid? EntidadId, object? Antes, object? Despues);

internal sealed class BitacoraEnMemoria : IBitacora
{
    public List<RegistroPedido> Registros { get; } = [];

    public void Registrar(string accion, string entidad, Guid? entidadId, object? antes = null, object? despues = null) =>
        Registros.Add(new RegistroPedido(accion, entidad, entidadId, antes, despues));
}

/// <summary>Unidad de trabajo que regresa el resultado que se le indique.</summary>
internal sealed class UnidadDeTrabajoFalsa(Resultado? resultado = null) : IUnidadDeTrabajo
{
    public int Guardados { get; private set; }

    public Task<Resultado> GuardarCambiosAsync(CancellationToken ct)
    {
        Guardados++;
        return Task.FromResult(resultado ?? Resultado.Exito());
    }
}

internal sealed class ArchivosEnMemoria : IAlmacenArchivos
{
    public Dictionary<string, byte[]> Guardados { get; } = [];

    /// <summary>El disco no deja escribir.</summary>
    public bool Falla { get; set; }

    public Task GuardarAsync(string clave, ReadOnlyMemory<byte> contenido, CancellationToken ct)
    {
        if (Falla)
        {
            throw new IOException("Sin espacio.");
        }

        Guardados[clave] = contenido.ToArray();
        return Task.CompletedTask;
    }

    public Task<byte[]?> LeerAsync(string clave, CancellationToken ct) => Task.FromResult(Guardados.GetValueOrDefault(clave));

    public Task BorrarAsync(string clave, CancellationToken ct) => throw new NotSupportedException("RNF-CUM-01.");
}

internal sealed class TextosEnMemoria : ITextosDelPdfRepositorio
{
    /// <summary>null: la empresa no los ha configurado.</summary>
    public TextosDelPdf? Guardados { get; set; }

    public Task<TextosDelPdf?> ObtenerAsync(CancellationToken ct) => Task.FromResult(Guardados);

    public void Agregar(TextosDelPdf textos) => Guardados = textos;
}

/// <summary>Los catálogos de la factura de las pruebas; anota en qué fecha se consultan.</summary>
internal sealed class CatalogosFalsos : ICatalogosSat
{
    public HashSet<DateOnly> Fechas { get; } = [];

    public Task<ClaveSat?> ObtenerVigenteAsync(CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct)
    {
        Fechas.Add(fecha);
        return Task.FromResult(clave == "G03"
            ? null
            : new ClaveSat(clave, $"{catalogo} {clave}", fecha, null, new Dictionary<string, string>()));
    }

    public Task<IReadOnlyList<ClaveSat>> ListarVigentesAsync(
        CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct) => throw new NotSupportedException();
}

/// <summary>Un "PDF" que solo recuerda qué se le pidió.</summary>
internal sealed class PdfFalso : IPdfDeFactura
{
    public List<FacturaPorImprimir> Pedidos { get; } = [];

    public byte[] Generar(FacturaPorImprimir factura)
    {
        Pedidos.Add(factura);
        return [(byte)Pedidos.Count];
    }
}

internal sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => ahora;
}
