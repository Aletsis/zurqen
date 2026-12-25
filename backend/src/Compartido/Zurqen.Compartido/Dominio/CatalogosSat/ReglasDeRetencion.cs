namespace Zurqen.Compartido.Dominio.CatalogosSat;

/// <summary>
/// Qué IVA retiene una persona moral al pagar un producto o servicio. Depende de lo que se vende y no del régimen, así que se
/// elige en cada producto (RF-COM-03). Se guarda y viaja por nombre: no se renombra.
/// </summary>
public enum RetencionDeIva
{
    /// <summary>Venta de productos y servicios de carácter empresarial.</summary>
    Ninguna,

    /// <summary>Servicio personal, comisión o renta de bienes, de una persona física.</summary>
    DosTercerasPartes,

    /// <summary>Autotransporte terrestre de bienes, lo preste una persona física o una moral.</summary>
    Autotransporte,
}

/// <summary>
/// Las retenciones que lleva un CFDI (RF-FIS-03): ley del ISR, artículo 113-J; ley del IVA, artículos 1o.-A y 14, y artículo 3
/// de su reglamento. Solo retiene un cliente que es persona moral.
/// </summary>
public static class ReglasDeRetencion
{
    /// <summary>Régimen Simplificado de Confianza, en <c>c_RegimenFiscal</c>.</summary>
    public const string Resico = "626";

    /// <summary>1.25 % del importe sin IVA.</summary>
    public const decimal TasaDeIsr = 0.0125m;

    /// <summary>4 % del importe sin IVA.</summary>
    public const decimal TasaDeAutotransporte = 0.04m;

    /// <summary>Si a esta empresa le retienen ISR las personas morales: una persona física en RESICO.</summary>
    public static bool EsResicoDePersonaFisica(Rfc emisor, string regimenFiscal) =>
        emisor.EsPersonaFisica && regimenFiscal == Resico;

    /// <param name="emisorSinRetencion">El SAT marcó a la empresa como no obligada a que le retengan ISR.</param>
    /// <param name="receptor">null si el cliente todavía no tiene datos fiscales.</param>
    public static bool LlevaIsr(Rfc emisor, string regimenFiscal, bool emisorSinRetencion, Rfc? receptor) =>
        receptor is { EsPersonaMoral: true } && !emisorSinRetencion && EsResicoDePersonaFisica(emisor, regimenFiscal);

    /// <summary>La tasa sobre el importe sin IVA, con los seis decimales del CFDI; null si no se retiene.</summary>
    /// <param name="tasaTrasladada">La del IVA de la partida: 0.16 o 0.08. Sin IVA que trasladar no hay qué retener.</param>
    public static decimal? TasaDeIva(RetencionDeIva retencion, Rfc emisor, Rfc? receptor, decimal? tasaTrasladada) =>
        (retencion, tasaTrasladada) switch
        {
            _ when receptor is not { EsPersonaMoral: true } => null,
            (_, null or 0m) => null,
            (RetencionDeIva.DosTercerasPartes, { } tasa) when emisor.EsPersonaFisica => decimal.Round(tasa * 2 / 3, 6),
            (RetencionDeIva.Autotransporte, _) => TasaDeAutotransporte,
            _ => null,
        };
}
