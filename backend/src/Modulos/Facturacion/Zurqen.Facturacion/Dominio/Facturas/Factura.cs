using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Contratos.Impuestos;

namespace Zurqen.Facturacion.Dominio.Facturas;

/// <summary>De dónde salió una factura que no se capturó desde cero: por ejemplo, de una cotización.</summary>
/// <param name="Modulo">La clave del módulo que la pidió.</param>
public sealed record OrigenDeFactura(string Modulo, Guid DocumentoId);

/// <summary>Todo lo que se guarda de una factura, ya revisado.</summary>
/// <param name="Documento">Lo que calculó el motor con esas mismas <paramref name="Partidas"/>, en el mismo orden.</param>
public sealed record DatosDeFactura(
    Guid SucursalId,
    Guid SerieId,
    ClienteDeFactura Cliente,
    CondicionesDeFactura Condiciones,
    IReadOnlyList<DatosDePartida> Partidas,
    DocumentoCalculado Documento);

/// <summary>
/// Una factura de ingreso en pesos (RF-FAC-01). Guarda su propia copia de los datos del cliente y de los productos, y los
/// importes que calculó el motor: de ella salen el XML y el PDF, nunca de los catálogos vivos. El folio se toma al emitirla.
/// </summary>
public sealed class Factura : EntidadDeEmpresa, IConBusqueda
{
    private readonly List<PartidaDeFactura> partidas = [];

    /// <summary>Para EF Core.</summary>
    private Factura()
    {
        NombreDelCliente = UsoCfdi = MetodoPago = FormaPago = Busqueda = string.Empty;
    }

    public EstadoDeFactura Estado { get; private set; } = EstadoDeFactura.Borrador;

    public Guid SucursalId { get; private set; }

    /// <summary>La serie de la que tomará su folio al timbrarse.</summary>
    public Guid SerieId { get; private set; }

    public Guid ClienteId { get; private set; }

    public string NombreDelCliente { get; private set; }

    public Rfc? Rfc { get; private set; }

    public string? NombreFiscal { get; private set; }

    public string? RegimenFiscal { get; private set; }

    public string? CodigoPostal { get; private set; }

    public string UsoCfdi { get; private set; }

    public string MetodoPago { get; private set; }

    public string FormaPago { get; private set; }

    public string? Observaciones { get; private set; }

    /// <summary>null si se capturó desde cero.</summary>
    public string? OrigenModulo { get; private set; }

    public Guid? OrigenDocumentoId { get; private set; }

    public decimal Subtotal { get; private set; }

    public decimal TotalTrasladado { get; private set; }

    public decimal TotalRetenido { get; private set; }

    public decimal Total { get; private set; }

    /// <summary>El prefijo de la serie al emitirla; null mientras es borrador, como todo lo de la emisión.</summary>
    public string? PrefijoDeSerie { get; private set; }

    public long? Folio { get; private set; }

    public DateTime? FechaDeExpedicion { get; private set; }

    public string? LugarDeExpedicion { get; private set; }

    public string? ClaveDeEmision { get; private set; }

    /// <summary>null mientras es borrador.</summary>
    public EmisionDeFactura? Emision =>
        Folio is { } folio
            ? new EmisionDeFactura(PrefijoDeSerie!, folio, FechaDeExpedicion!.Value, LugarDeExpedicion!, ClaveDeEmision!)
            : null;

    /// <summary>Los nombres y el RFC del cliente y, ya emitida, el folio.</summary>
    public string Busqueda { get; private set; }

    /// <summary>En el orden en que se capturaron.</summary>
    public IReadOnlyList<PartidaDeFactura> Partidas => [.. partidas.OrderBy(p => p.Orden)];

    /// <summary>La copia del cliente que lleva la factura.</summary>
    public ClienteDeFactura Cliente =>
        new(
            ClienteId,
            NombreDelCliente,
            Rfc is null ? null : new ReceptorDeFactura(Rfc, NombreFiscal!, RegimenFiscal!, CodigoPostal!));

    /// <summary>Los importes guardados, con el resumen por impuesto que llevan el CFDI y la pantalla.</summary>
    public DocumentoCalculado Documento
    {
        get
        {
            var calculadas = Partidas.Select(p => p.Calculada).ToList();
            return new DocumentoCalculado(
                calculadas,
                Subtotal,
                [
                    .. calculadas.SelectMany(p => p.Traslados)
                        .GroupBy(t => (t.Impuesto, t.Factor, t.Tasa))
                        .Select(g => new ImpuestoCalculado(
                            g.Key.Impuesto,
                            g.Key.Factor,
                            g.Key.Tasa,
                            g.Sum(t => t.Base),
                            g.Key.Tasa is null ? null : g.Sum(t => t.Importe))),
                ],
                [
                    .. calculadas.SelectMany(p => p.Retenciones)
                        .GroupBy(r => r.Impuesto)
                        .Select(g => new RetencionDelDocumento(g.Key, g.Sum(r => r.Importe ?? 0m))),
                ],
                TotalTrasladado,
                TotalRetenido,
                Total);
        }
    }

    public static Factura Crear(DatosDeFactura datos, OrigenDeFactura? origen = null)
    {
        var factura = new Factura { OrigenModulo = origen?.Modulo, OrigenDocumentoId = origen?.DocumentoId };
        factura.Editar(datos);
        return factura;
    }

    /// <summary>
    /// Deja de ser borrador (RF-FAC-02): toma su folio y su fecha, y desde aquí ya no se edita ni se elimina.
    /// </summary>
    public void Emitir(EmisionDeFactura emision)
    {
        ExigirBorrador();
        (PrefijoDeSerie, Folio, FechaDeExpedicion) = (emision.Serie, emision.Folio, emision.Fecha);
        (LugarDeExpedicion, ClaveDeEmision) = (emision.LugarDeExpedicion, emision.Clave);
        Estado = EstadoDeFactura.PorTimbrar;
        Busqueda = $"{Busqueda} {TextoDeBusqueda.Normalizar(emision.FolioCompleto)}";
    }

    /// <summary>Reemplaza todo, también las partidas, con lo que se capturó y los datos de hoy del cliente y los productos.</summary>
    public void Editar(DatosDeFactura datos)
    {
        ExigirBorrador();
        SucursalId = datos.SucursalId;
        SerieId = datos.SerieId;
        var receptor = datos.Cliente.Receptor;
        (ClienteId, NombreDelCliente) = (datos.Cliente.Id, datos.Cliente.Nombre);
        (Rfc, NombreFiscal, RegimenFiscal, CodigoPostal) =
            (receptor?.Rfc, receptor?.NombreFiscal, receptor?.RegimenFiscal, receptor?.CodigoPostal);
        UsoCfdi = datos.Condiciones.UsoCfdi;
        MetodoPago = datos.Condiciones.MetodoPago;
        FormaPago = datos.Condiciones.FormaPago;
        Observaciones = datos.Condiciones.Observaciones;
        (Subtotal, TotalTrasladado, TotalRetenido, Total) =
            (datos.Documento.Subtotal, datos.Documento.TotalTrasladado, datos.Documento.TotalRetenido, datos.Documento.Total);
        partidas.Clear();
        partidas.AddRange(datos.Partidas.Select((p, orden) => new PartidaDeFactura(orden, p)));
        Busqueda = TextoDeBusqueda.Normalizar($"{NombreDelCliente} {NombreFiscal} {Rfc}");
    }

    /// <summary>Los casos de uso lo revisan antes, para explicarlo; esto evita que uno lo olvide.</summary>
    private void ExigirBorrador()
    {
        if (Estado != EstadoDeFactura.Borrador)
        {
            throw new InvalidOperationException("Una factura emitida no se cambia.");
        }
    }
}
