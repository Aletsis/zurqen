using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Fiscal.Contratos.Impuestos;
using Zurqen.Nucleo.Contratos.Empresas;

namespace Zurqen.Facturacion.Dominio.Facturas;

/// <summary>
/// Las retenciones que lleva cada producto en una factura (RF-FIS-03): dependen de quién factura, a quién y qué. Solo las lleva
/// lo que desglosa impuestos (objeto 02): los demás no admiten ese nodo en el CFDI.
/// </summary>
/// <param name="Receptor">null si el cliente todavía no tiene datos fiscales: entonces no hay retenciones.</param>
/// <param name="IsrQuitado">Quien factura quitó la retención de ISR que se propone.</param>
public sealed record RetencionesDeFactura(EmisorDeEmpresa Emisor, Rfc? Receptor, bool IsrQuitado)
{
    /// <summary>Si a este producto le toca la retención de ISR, aunque la hayan quitado.</summary>
    public bool TocaIsr(ProductoDeEmpresa producto) =>
        producto.ObjetoImp == ClavesDeImpuestos.ObjetoConImpuestos
        && ReglasDeRetencion.LlevaIsr(Emisor.Rfc, Emisor.RegimenFiscal, Emisor.SinRetencionDeIsr, Receptor);

    public IReadOnlyList<ImpuestoPorCalcular> De(ProductoDeEmpresa producto)
    {
        var trasladada = producto.Impuestos
            .FirstOrDefault(i => i is { Tipo: TipoDeImpuesto.Traslado, Impuesto: ClavesDeImpuestos.Iva })?.Tasa;
        var deIva = ReglasDeRetencion.TasaDeIva(producto.RetencionDeIva, Emisor.Rfc, Receptor, trasladada);
        return
        [
            .. !IsrQuitado && TocaIsr(producto)
                ? [new ImpuestoPorCalcular(ClavesDeImpuestos.Isr, ClavesDeImpuestos.Tasa, ReglasDeRetencion.TasaDeIsr)]
                : Array.Empty<ImpuestoPorCalcular>(),
            .. deIva is { } tasa
                ? [new ImpuestoPorCalcular(ClavesDeImpuestos.Iva, ClavesDeImpuestos.Tasa, tasa)]
                : Array.Empty<ImpuestoPorCalcular>(),
        ];
    }
}
