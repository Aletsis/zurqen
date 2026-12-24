using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Aplicacion.Facturas;

namespace Zurqen.Facturacion.Aplicacion.Archivos;

/// <param name="Nombre">Con el que se descarga.</param>
public sealed record ArchivoDeFactura(byte[] Contenido, string Nombre);

/// <summary>El XML de una factura timbrada, tal como lo regresó el PAC (RF-FAC-06).</summary>
public sealed record DescargarXml(Guid FacturaId);

/// <summary>La representación impresa de una factura timbrada (RF-FAC-06).</summary>
public sealed record DescargarPdf(Guid FacturaId);

public sealed class DescargarXmlManejador(IFacturasRepositorio facturas) : IManejador<DescargarXml, ArchivoDeFactura>
{
    /// <summary>De la base y no del almacén: es el documento legal.</summary>
    public async Task<Resultado<ArchivoDeFactura>> ManejarAsync(DescargarXml solicitud, CancellationToken ct) =>
        await facturas.ObtenerTimbradaAsync(solicitud.FacturaId, ct) is { } factura
            ? new ArchivoDeFactura(factura.Xml, $"{factura.Nombre}.xml")
            : await SinTimbre.PorQueAsync(facturas, solicitud.FacturaId, ct);
}

public sealed class DescargarPdfManejador(IFacturasRepositorio facturas, ArchivosDeFactura archivos)
    : IManejador<DescargarPdf, ArchivoDeFactura>
{
    public async Task<Resultado<ArchivoDeFactura>> ManejarAsync(DescargarPdf solicitud, CancellationToken ct) =>
        await facturas.ObtenerTimbradaAsync(solicitud.FacturaId, ct) is { } factura
            ? new ArchivoDeFactura(await archivos.PdfAsync(factura, ct), $"{factura.Nombre}.pdf")
            : await SinTimbre.PorQueAsync(facturas, solicitud.FacturaId, ct);
}

file static class SinTimbre
{
    public static async Task<Error> PorQueAsync(IFacturasRepositorio facturas, Guid id, CancellationToken ct) =>
        await facturas.ObtenerAsync(id, ct) is null
            ? ErroresDeFacturas.NoExiste()
            : new ErrorDeConflicto("La factura todavía no está timbrada, así que no tiene XML ni PDF.");
}
