using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Bitacora;
using Zurqen.Facturacion.Dominio.Textos;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Facturacion.Aplicacion.Textos;

public interface ITextosDelPdfRepositorio
{
    /// <summary>Los de la empresa activa; null si no los ha configurado.</summary>
    Task<TextosDelPdf?> ObtenerAsync(CancellationToken ct);

    void Agregar(TextosDelPdf textos);
}

/// <param name="Texto">Se conserva aunque no se muestre.</param>
public sealed record TextoDelPdfDto(bool Mostrar, string? Texto)
{
    public static TextoDelPdfDto De(TextoDelPdf texto) => new(texto.Mostrar, texto.Texto);
}

/// <summary>Qué textos llevan los PDF, como se ven y como se capturan (RF-FAC-13).</summary>
/// <param name="MostrarObservaciones">Las que se capturan en cada factura.</param>
/// <param name="Fijo">En todas las facturas.</param>
/// <param name="DeContado">Solo en las de contado (PUE).</param>
/// <param name="DeCredito">Solo en las de crédito (PPD).</param>
public sealed record TextosDelPdfDto(
    bool MostrarObservaciones, TextoDelPdfDto Fijo, TextoDelPdfDto DeContado, TextoDelPdfDto DeCredito)
{
    public static TextosDelPdfDto De(TextosDelPdf textos) => new(
        textos.MostrarObservaciones,
        TextoDelPdfDto.De(textos.Fijo),
        TextoDelPdfDto.De(textos.DeContado),
        TextoDelPdfDto.De(textos.DeCredito));
}

public sealed record ObtenerTextosDelPdf;

public sealed class ObtenerTextosDelPdfManejador(ITextosDelPdfRepositorio repositorio)
    : IManejador<ObtenerTextosDelPdf, TextosDelPdfDto>
{
    public async Task<Resultado<TextosDelPdfDto>> ManejarAsync(ObtenerTextosDelPdf consulta, CancellationToken ct) =>
        TextosDelPdfDto.De(await repositorio.ObtenerAsync(ct) ?? TextosDelPdf.Crear());
}

/// <summary>Guarda qué dicen los PDF de lo que se emita desde ahora: lo ya emitido conserva los suyos.</summary>
public sealed record GuardarTextosDelPdf(TextosDelPdfDto Datos);

public sealed class GuardarTextosDelPdfManejador(
    ITextosDelPdfRepositorio repositorio, IBitacora bitacora, IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<GuardarTextosDelPdf, TextosDelPdfDto>
{
    public async Task<Resultado<TextosDelPdfDto>> ManejarAsync(GuardarTextosDelPdf comando, CancellationToken ct)
    {
        var datos = comando.Datos;
        var fijo = Revisar("fijo.texto", datos.Fijo);
        var deContado = Revisar("deContado.texto", datos.DeContado);
        var deCredito = Revisar("deCredito.texto", datos.DeCredito);
        if (ErrorDeValidacion.Unir(
            fijo.Error as ErrorDeValidacion, deContado.Error as ErrorDeValidacion, deCredito.Error as ErrorDeValidacion) is { } error)
        {
            return error;
        }

        var guardados = await repositorio.ObtenerAsync(ct);
        var textos = guardados ?? TextosDelPdf.Crear();
        var antes = TextosDelPdfDto.De(textos);
        textos.Cambiar(datos.MostrarObservaciones, fijo.Valor, deContado.Valor, deCredito.Valor);
        var despues = TextosDelPdfDto.De(textos);
        if (antes == despues)
        {
            return despues;
        }

        if (guardados is null)
        {
            repositorio.Agregar(textos);
        }

        bitacora.Registrar(
            AccionesDeFacturacion.TextosCambiados, AccionesDeFacturacion.EntidadTextosDelPdf, textos.Id, antes, despues);
        return (await unidadDeTrabajo.GuardarCambiosAsync(ct)).Error is { } sinGuardar ? sinGuardar : despues;
    }

    /// <summary>Sin él en la petición, no se muestra.</summary>
    private static Resultado<TextoDelPdf> Revisar(string campo, TextoDelPdfDto? texto) =>
        TextoDelPdf.Crear(campo, texto?.Mostrar == true, texto?.Texto);
}
