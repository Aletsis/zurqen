namespace Zurqen.Nucleo.Empresas;

/// <summary>Contribuyente emisor. Cada empresa ve solo sus propios datos.</summary>
public sealed class Empresa
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>RFC: 12 caracteres para persona moral, 13 para persona física.</summary>
    public required string Rfc { get; set; }

    /// <summary>Nombre o razón social exactamente como aparece en la constancia de situación fiscal.</summary>
    public required string RazonSocial { get; set; }

    /// <summary>Clave del catálogo c_RegimenFiscal del SAT (por ejemplo 601).</summary>
    public required string RegimenFiscal { get; set; }

    /// <summary>Código postal del domicilio fiscal (lugar de expedición).</summary>
    public required string CodigoPostal { get; set; }

    public DateTimeOffset CreadoEn { get; set; } = DateTimeOffset.UtcNow;
}
