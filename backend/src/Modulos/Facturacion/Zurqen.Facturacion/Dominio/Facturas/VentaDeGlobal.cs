using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Contratos.Impuestos;

namespace Zurqen.Facturacion.Dominio.Facturas;

/// <summary>El IVA que ya incluye el total de una venta. Se guarda por nombre en la bitácora: no se renombra.</summary>
public enum IvaDeVenta
{
    Tasa16,

    /// <summary>El de la región fronteriza (RF-FIS-05).</summary>
    Tasa8,

    Tasa0,

    Exento,
}

/// <summary>
/// Una venta a quien no pidió factura (RF-FAC-14): va como un concepto de la factura global. Un ticket con productos de distinto IVA
/// son varias, con el mismo folio y una por cada IVA.
/// </summary>
public static class VentaDeGlobal
{
    public const int LongitudMaximaDelFolio = 100;

    /// <summary>"No existe en el catálogo", que en la factura global es "público en general".</summary>
    private const string ClaveProdServ = "01010101";

    /// <summary>"Actividad" en <c>c_ClaveUnidad</c>.</summary>
    private const string ClaveUnidad = "ACT";

    private const string Descripcion = "Venta";

    /// <param name="calculada">Su base y su IVA, desglosados por el motor.</param>
    public static DatosDePartida Partida(string folio, IvaDeVenta iva, PartidaCalculada calculada) =>
        new(
            new ProductoDeFactura(
                null, Descripcion, folio, ClaveProdServ, ClaveUnidad, ClavesDeImpuestos.ObjetoConImpuestos, [Traslado(iva)], []),
            1m,
            calculada.Importe,
            calculada);

    public static ImpuestoPorCalcular Traslado(IvaDeVenta iva) =>
        iva == IvaDeVenta.Exento
            ? new ImpuestoPorCalcular(ClavesDeImpuestos.Iva, ClavesDeImpuestos.Exento, null)
            : new ImpuestoPorCalcular(ClavesDeImpuestos.Iva, ClavesDeImpuestos.Tasa, iva switch
            {
                IvaDeVenta.Tasa16 => 0.16m,
                IvaDeVenta.Tasa8 => 0.08m,
                _ => 0m,
            });

    /// <summary>El de una partida de factura global ya guardada.</summary>
    public static IvaDeVenta Iva(PartidaDeFactura partida) =>
        partida.Impuestos[0].Calculado.Tasa switch
        {
            null => IvaDeVenta.Exento,
            0.16m => IvaDeVenta.Tasa16,
            0.08m => IvaDeVenta.Tasa8,
            _ => IvaDeVenta.Tasa0,
        };

    /// <summary>Cómo se compara un folio: "a-12" y "A-12" son la misma venta.</summary>
    public static string Clave(string folio) => folio.ToUpperInvariant();
}

/// <summary>
/// Aparta el folio de una venta para la factura global que lo lleva: un índice único impide que esté en dos vigentes (RF-FAC-14). Se
/// libera al quitar la venta, al eliminar el borrador o al descartar la factura.
/// </summary>
public sealed class VentaApartada : EntidadDeEmpresa
{
    /// <summary>Para EF Core.</summary>
    private VentaApartada() => Folio = string.Empty;

    internal VentaApartada(Guid sucursalId, string folio) => (SucursalId, Folio) = (sucursalId, folio);

    public Guid FacturaId { get; private set; }

    /// <summary>Cada sucursal lleva sus propios folios.</summary>
    public Guid SucursalId { get; private set; }

    /// <summary>Como lo compara <see cref="VentaDeGlobal.Clave"/>.</summary>
    public string Folio { get; private set; }

    internal void Mover(Guid sucursalId) => SucursalId = sucursalId;
}
