using Zurqen.Nucleo.Multiempresa;

namespace Zurqen.Nucleo.Series;

public enum TipoDocumento
{
    Cotizacion,
    Factura,
    NotaCredito,
    Pago,
}

/// <summary>Serie de folios por tipo de documento (por ejemplo COT, A, NC).</summary>
public sealed class Serie : IEntidadDeEmpresa
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid EmpresaId { get; set; }

    public TipoDocumento TipoDocumento { get; set; }

    /// <summary>Prefijo que se imprime antes del folio; el CFDI admite hasta 25 caracteres.</summary>
    public required string Prefijo { get; set; }

    public long SiguienteFolio { get; set; } = 1;

    public DateTimeOffset CreadoEn { get; set; } = DateTimeOffset.UtcNow;
}
