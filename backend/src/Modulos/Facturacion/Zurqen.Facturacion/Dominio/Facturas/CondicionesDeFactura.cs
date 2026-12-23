using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Facturacion.Dominio.Facturas;

/// <summary>
/// Cómo se paga una factura y para qué la usa quien la recibe (RF-FAC-01). Aquí solo se revisa la forma: que las claves estén
/// vigentes y se admitan juntas lo dice <c>IReglasDelCfdi</c>, como aviso mientras es borrador.
/// </summary>
public sealed record CondicionesDeFactura
{
    /// <summary>Pago en una sola exhibición: de contado.</summary>
    public const string Contado = "PUE";

    /// <summary>Pago en parcialidades o diferido: a crédito.</summary>
    public const string Credito = "PPD";

    public const int LongitudMaximaDeObservaciones = 1000;

    private CondicionesDeFactura(string usoCfdi, string metodoPago, string formaPago, string? observaciones)
    {
        UsoCfdi = usoCfdi;
        MetodoPago = metodoPago;
        FormaPago = formaPago;
        Observaciones = observaciones;
    }

    public string UsoCfdi { get; }

    public string MetodoPago { get; }

    public string FormaPago { get; }

    /// <summary>Texto libre para el PDF; no va en el CFDI.</summary>
    public string? Observaciones { get; }

    public static Resultado<CondicionesDeFactura> Crear(
        string? usoCfdi, string? metodoPago, string? formaPago, string? observaciones)
    {
        var uso = usoCfdi?.Trim().ToUpperInvariant() ?? string.Empty;
        var metodo = metodoPago?.Trim().ToUpperInvariant() ?? string.Empty;
        var forma = formaPago?.Trim() ?? string.Empty;
        var notas = string.IsNullOrWhiteSpace(observaciones) ? null : observaciones.Trim();

        return ErrorDeValidacion.Unir(
            ReglasDeUsoDeCfdi.RevisarForma(uso),
            metodo is Contado or Credito
                ? null
                : ErrorDeValidacion.EnCampo("metodoPago", "Elige el método de pago: PUE (de contado) o PPD (a crédito)."),
            forma.Length == 2 && forma.All(char.IsAsciiDigit)
                ? null
                : ErrorDeValidacion.EnCampo("formaPago", "Elige la forma de pago del catálogo del SAT, por ejemplo 03."),
            notas?.Length > LongitudMaximaDeObservaciones
                ? ErrorDeValidacion.EnCampo("observaciones", "Las observaciones admiten hasta 1000 caracteres.")
                : null) is { } error
            ? error
            : new CondicionesDeFactura(uso, metodo, forma, notas);
    }
}
