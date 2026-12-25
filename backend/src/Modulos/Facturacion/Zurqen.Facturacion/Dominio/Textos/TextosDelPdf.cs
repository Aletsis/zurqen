using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Facturas;

namespace Zurqen.Facturacion.Dominio.Textos;

/// <summary>Un texto de la empresa y si se imprime. El que no se muestra se conserva, para volver a usarlo.</summary>
public sealed record TextoDelPdf(bool Mostrar, string? Texto)
{
    public const int LongitudMaxima = 2000;

    public static TextoDelPdf Ninguno => new(false, null);

    public static Resultado<TextoDelPdf> Crear(string campo, bool mostrar, string? texto)
    {
        var limpio = string.IsNullOrWhiteSpace(texto) ? null : texto.Trim().ReplaceLineEndings("\n");
        return limpio is null && mostrar
                ? ErrorDeValidacion.EnCampo(campo, "Escribe el texto o deja de mostrarlo.")
            : limpio?.Length > LongitudMaxima
                ? ErrorDeValidacion.EnCampo(campo, "El texto admite hasta 2000 caracteres.")
            : limpio?.Any(c => char.IsControl(c) && c is not ('\t' or '\n')) == true
                ? ErrorDeValidacion.EnCampo(campo, "El texto trae un carácter invisible. Bórralo y escríbelo otra vez.")
            : new TextoDelPdf(mostrar, limpio);
    }
}

/// <summary>
/// Qué textos llevan los PDF de la empresa (RF-FAC-13). Hay uno por empresa; la que no lo ha configurado solo muestra las
/// observaciones. Ninguno va en el CFDI.
/// </summary>
public sealed class TextosDelPdf : EntidadDeEmpresa
{
    /// <summary>Las que se capturan en cada factura.</summary>
    public bool MostrarObservaciones { get; private set; } = true;

    /// <summary>En todas las facturas.</summary>
    public TextoDelPdf Fijo { get; private set; } = TextoDelPdf.Ninguno;

    /// <summary>Solo en las de contado (PUE).</summary>
    public TextoDelPdf DeContado { get; private set; } = TextoDelPdf.Ninguno;

    /// <summary>Solo en las de crédito (PPD).</summary>
    public TextoDelPdf DeCredito { get; private set; } = TextoDelPdf.Ninguno;

    public static TextosDelPdf Crear() => new();

    public void Cambiar(bool mostrarObservaciones, TextoDelPdf fijo, TextoDelPdf deContado, TextoDelPdf deCredito) =>
        (MostrarObservaciones, Fijo, DeContado, DeCredito) = (mostrarObservaciones, fijo, deContado, deCredito);

    /// <summary>Los de una factura: el de su forma de cobro y después el fijo, separados por un renglón. null si no lleva.</summary>
    public string? Para(string metodoPago)
    {
        TextoDelPdf[] suyos = [metodoPago == CondicionesDeFactura.Credito ? DeCredito : DeContado, Fijo];
        var visibles = suyos.Where(t => t.Mostrar).Select(t => t.Texto).ToList();
        return visibles.Count == 0 ? null : string.Join("\n\n", visibles);
    }
}
