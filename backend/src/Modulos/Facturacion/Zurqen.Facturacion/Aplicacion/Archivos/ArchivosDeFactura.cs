using System.Globalization;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Pac;

namespace Zurqen.Facturacion.Aplicacion.Archivos;

/// <summary>Lo que hace falta para entregar una factura timbrada.</summary>
/// <param name="Fecha">La de expedición.</param>
/// <param name="Xml">El documento legal, como lo regresó el PAC.</param>
/// <param name="Observaciones">null si no tiene o la empresa no las mostraba al emitir.</param>
/// <param name="Logotipo">Su clave en el almacén; null si la empresa no tenía al emitir.</param>
public sealed record FacturaTimbrada(
    string Folio, DateTime Fecha, Guid Uuid, byte[] Xml, string? Observaciones, AmbienteDelPac Ambiente, string? Logotipo,
    string? Textos = null)
{
    /// <summary>Como se descarga, sin extensión: "F12_2382712D-A6D0-024C-1DCA-09B5FCB5B8EB".</summary>
    public string Nombre => $"{Folio}_{Uuid.ToString().ToUpperInvariant()}";

    /// <summary>Dónde se guarda. La carpeta es el mes de expedición, para quien respalda o busca en el servidor.</summary>
    public string Clave(string extension) =>
        $"facturas/{Fecha.ToString("yyyy/MM", CultureInfo.InvariantCulture)}/{Uuid:D}.{extension}";
}

/// <summary>
/// El XML y el PDF de las facturas timbradas en <see cref="IAlmacenArchivos"/> (RF-FAC-06). Son copias: el XML que vale está en la
/// base (RNF-CUM-01) y el PDF sale de él, así que un archivo perdido se vuelve a hacer.
/// </summary>
public sealed class ArchivosDeFactura(
    IFacturasRepositorio facturas, IAlmacenArchivos archivos, ICatalogosSat catalogos, IPdfDeFactura pdf)
{
    /// <summary>Los de una factura recién timbrada.</summary>
    public async Task GuardarAsync(Guid facturaId, CancellationToken ct) =>
        await GuardarAsync(
            await facturas.ObtenerTimbradaAsync(facturaId, ct)
                ?? throw new InvalidOperationException($"La factura {facturaId} no está timbrada."),
            ct);

    /// <summary>El guardado, para que siempre se entregue el mismo; si falta, se hace ahora.</summary>
    public async Task<byte[]> PdfAsync(FacturaTimbrada factura, CancellationToken ct) =>
        await archivos.LeerAsync(factura.Clave("pdf"), ct) ?? await GuardarAsync(factura, ct);

    private async Task<byte[]> GuardarAsync(FacturaTimbrada factura, CancellationToken ct)
    {
        await archivos.GuardarAsync(factura.Clave("xml"), factura.Xml, ct);
        var cfdi = CfdiImpreso.Leer(factura.Xml);
        var contenido = pdf.Generar(new FacturaPorImprimir(
            cfdi,
            await DescripcionesAsync(cfdi, ct),
            factura.Observaciones,
            factura.Logotipo is { } logotipo ? await archivos.LeerAsync(logotipo, ct) : null,
            factura.Ambiente != AmbienteDelPac.Produccion,
            factura.Textos));
        await archivos.GuardarAsync(factura.Clave("pdf"), contenido, ct);
        return contenido;
    }

    /// <summary>Las que tenían las claves del CFDI el día que se emitió.</summary>
    private async Task<DescripcionesDelSat> DescripcionesAsync(CfdiImpreso cfdi, CancellationToken ct)
    {
        (CatalogoSat Catalogo, string Clave)[] claves =
        [
            (CatalogoSat.RegimenFiscal, cfdi.Emisor.RegimenFiscal),
            (CatalogoSat.RegimenFiscal, cfdi.Receptor.RegimenFiscal),
            (CatalogoSat.UsoCfdi, cfdi.UsoCfdi),
            (CatalogoSat.MetodoPago, cfdi.MetodoPago),
            (CatalogoSat.FormaPago, cfdi.FormaPago),
            (CatalogoSat.Moneda, cfdi.Moneda),
            (CatalogoSat.TipoDeComprobante, cfdi.TipoDeComprobante),
            (CatalogoSat.Exportacion, cfdi.Exportacion),
            .. cfdi.Conceptos.Select(c => (CatalogoSat.ClaveUnidad, c.ClaveUnidad)),
            .. cfdi.Conceptos.Select(c => (CatalogoSat.ObjetoImp, c.ObjetoImp)),
        ];
        var descripciones = new Dictionary<(CatalogoSat, string), string>();
        foreach (var (catalogo, clave) in claves.Distinct())
        {
            if (await catalogos.ObtenerVigenteAsync(catalogo, clave, DateOnly.FromDateTime(cfdi.Fecha), ct) is { } vigente)
            {
                descripciones[(catalogo, clave)] = vigente.Descripcion;
            }
        }

        return new DescripcionesDelSat(descripciones);
    }
}
