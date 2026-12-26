using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Fiscal.Contratos.Impuestos;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Contratos.Sucursales;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>Una venta como se captura (RF-FAC-15).</summary>
/// <param name="Folio">El de su ticket o nota, de 1 a 100 caracteres. Se repite solo si el ticket tiene productos de distinto IVA.</param>
/// <param name="Total">En pesos, con el IVA incluido, como texto: "1,234.50".</param>
/// <param name="Iva">El que ya incluye el total.</param>
public sealed record VentaCapturada(string? Folio, string? Total, IvaDeVenta? Iva);

/// <summary>Una factura global como se captura (RF-FAC-14). El cliente, el uso y el método de pago son siempre los mismos.</summary>
/// <param name="Mes">De 1 a 12.</param>
/// <param name="FormaPago">Su clave en <c>c_FormaPago</c>: la de la venta de mayor importe.</param>
public sealed record FacturaGlobalCapturada(
    Guid? SucursalId,
    Guid? SerieId,
    Periodicidad? Periodicidad,
    int? Mes,
    int? Anio,
    string? FormaPago,
    string? Observaciones,
    IReadOnlyList<VentaCapturada?>? Ventas);

/// <summary>Revisa una factura global capturada y la deja lista para guardarse. Los errores van en su venta, "ventas.0.total".</summary>
public sealed class PreparacionDeFacturaGlobal(
    IConsultaSucursales sucursales, IConsultaSeries series, IFacturasRepositorio facturas, ICalculadoraDeImpuestos calculadora)
{
    public const int Maximo = 2000;

    private const string SinEfectosFiscales = "S01";

    /// <param name="guardada">La que se edita; null si es nueva.</param>
    public async Task<Resultado<DatosDeFactura>> PrepararAsync(
        FacturaGlobalCapturada datos, Factura? guardada, CancellationToken ct)
    {
        var sucursal = datos.SucursalId is { } sucursalId ? await sucursales.ObtenerAsync(sucursalId, ct) : null;
        var serie = datos.SerieId is { } serieId ? await series.ObtenerAsync(serieId, ct) : null;
        var periodo = PeriodoGlobal.Crear(datos.Periodicidad, datos.Mes, datos.Anio);
        var condiciones = CondicionesDeFactura.Crear(
            SinEfectosFiscales, CondicionesDeFactura.Contado, datos.FormaPago, datos.Observaciones);
        var ventas = PrepararVentas(datos.Ventas);
        var repetidas = sucursal is null || ventas.Error is not null
            ? null
            : await RevisarQueNoEstenEnOtraAsync(sucursal.Id, ventas.Valor.Partidas, guardada, ct);

        return ErrorDeValidacion.Unir(
            LugarDeFactura.RevisarSucursal(sucursal, guardada),
            LugarDeFactura.RevisarSerie(serie, sucursal, guardada),
            periodo.Error,
            condiciones.Error,
            ventas.Error,
            repetidas) is { } error
            ? error
            : new DatosDeFactura(
                sucursal!.Id,
                serie!.Id,
                ClienteDeFactura.PublicoEnGeneral(sucursal.CodigoPostal),
                condiciones.Valor,
                ventas.Valor.Partidas,
                ventas.Valor.Documento,
                Global: periodo.Valor);
    }

    /// <summary>Lee las ventas y separa su IVA con el motor.</summary>
    public Resultado<(IReadOnlyList<DatosDePartida> Partidas, DocumentoCalculado Documento)> PrepararVentas(
        IReadOnlyList<VentaCapturada?>? capturadas)
    {
        var ventas = capturadas ?? [];
        if (ventas.Count > Maximo)
        {
            return ErrorDeValidacion.EnCampo(
                "ventas", $"Una factura global admite hasta {Maximo:#,##0} ventas. Repártelas en periodos más cortos.");
        }

        var vistas = new HashSet<(string, IvaDeVenta?)>();
        var deCaptura = ErrorDeValidacion.Unir(
            [.. ventas.Select((v, i) => RevisarVenta(v, vistas)?.Dentro($"ventas.{i}"))]);

        // Lo que no es un número se calcula como cero: el motor lo rechaza en su campo, junto con los demás errores.
        var documento = calculadora.Desglosar(
        [
            .. ventas.Select(v => new VentaPorDesglosar(
                MontoEnTexto.Leer(v?.Total, 12, 2) ?? 0m, VentaDeGlobal.Traslado(v?.Iva ?? IvaDeVenta.Tasa16))),
        ]);
        return ErrorDeValidacion.Unir(deCaptura, documento.Error) is { } error
            ? error
            : (
                [.. ventas.Select((v, i) => VentaDeGlobal.Partida(v!.Folio!.Trim(), v.Iva!.Value, documento.Valor.Partidas[i]))],
                documento.Valor);
    }

    private static ErrorDeValidacion? RevisarVenta(VentaCapturada? venta, HashSet<(string, IvaDeVenta?)> vistas)
    {
        var folio = venta?.Folio?.Trim() ?? string.Empty;
        return ErrorDeValidacion.Unir(
            folio.Length is 0 or > VentaDeGlobal.LongitudMaximaDelFolio
                ? ErrorDeValidacion.EnCampo(
                    "folio", $"Escribe el folio de la venta, de hasta {VentaDeGlobal.LongitudMaximaDelFolio} caracteres.")
                : ReglasDeTextoDelCfdi.Revisar("folio", folio)
                ?? (vistas.Add((VentaDeGlobal.Clave(folio), venta!.Iva))
                    ? null
                    : ErrorDeValidacion.EnCampo("folio", $"La venta {folio} está repetida con el mismo IVA. Déjala una sola vez.")),
            venta?.Iva is { } iva && Enum.IsDefined(iva)
                ? null
                : ErrorDeValidacion.EnCampo("iva", "Elige el IVA que incluye la venta."));
    }

    private async Task<ErrorDeValidacion?> RevisarQueNoEstenEnOtraAsync(
        Guid sucursalId, IReadOnlyList<DatosDePartida> partidas, Factura? guardada, CancellationToken ct)
    {
        var claves = partidas.Select(p => VentaDeGlobal.Clave(p.Producto.NumeroIdentificacion!)).ToList();
        var enOtra = await facturas.BuscarVentasApartadasAsync(sucursalId, claves, guardada?.Id, ct);
        return ErrorDeValidacion.Unir(
        [
            .. partidas.Select((p, i) => !enOtra.TryGetValue(claves[i], out var factura)
                ? null
                : ErrorDeValidacion.EnCampo(
                    $"ventas.{i}.folio",
                    $"La venta {p.Producto.NumeroIdentificacion} ya está en "
                    + (factura is null ? "otro borrador de factura global." : $"la factura global {factura}."))),
        ]);
    }
}
