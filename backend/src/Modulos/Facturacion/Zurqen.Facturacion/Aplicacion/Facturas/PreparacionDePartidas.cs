using Zurqen.Comercial.Contratos.Permisos;
using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Fiscal.Contratos.Impuestos;
using Zurqen.Nucleo.Contratos.Empresas;
using Zurqen.Nucleo.Contratos.Permisos;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>Lo que se captura de las partidas y de lo que dependen sus importes.</summary>
/// <param name="Descuento">Sobre el total (RF-FAC-12).</param>
/// <param name="Receptor">El RFC del cliente; null si no se ha elegido o no tiene datos fiscales.</param>
/// <param name="QuitarIsr">Sin la retención de ISR, aunque le toque.</param>
public sealed record PartidasPorPreparar(
    IReadOnlyList<PartidaCapturada?>? Partidas, DescuentoCapturado? Descuento, Rfc? Receptor, bool QuitarIsr);

/// <summary>Las partidas con sus importes ya calculados.</summary>
/// <param name="Descuento">El del total, ya leído.</param>
/// <param name="TocaIsr">Le toca retención de ISR, aunque la hayan quitado (RF-FIS-03).</param>
public sealed record PartidasPreparadas(
    IReadOnlyList<DatosDePartida> Partidas, DocumentoCalculado Documento, bool TocaIsr, DescuentoPorCalcular? Descuento);

/// <summary>
/// De lo que se captura a lo que se guarda: lee los productos, propone su precio y sus retenciones, y calcula con el motor
/// (RF-FAC-01, RF-FAC-12, RF-FIS-03). Los errores van en su partida, "partidas.0.cantidad".
/// </summary>
public sealed class PreparacionDePartidas(
    IConsultaProductos productos, ICalculadoraDeImpuestos calculadora, IPermisosDeLaSesion permisos, IConsultaEmpresa empresa)
{
    /// <summary>Más que las de cualquier factura real; evita calcular listas sin fin.</summary>
    public const int Maximo = 500;

    private const int Enteros = 12;
    private const int Decimales = 6;

    /// <param name="captura">Lo que se quiere guardar o calcular.</param>
    /// <param name="guardada">
    /// La factura que se edita: sus productos se admiten aunque ya estén dados de baja, y sus precios y descuentos, aunque
    /// quien la edita no pueda darlos.
    /// </param>
    public async Task<Resultado<PartidasPreparadas>> PrepararAsync(
        PartidasPorPreparar captura, Factura? guardada, CancellationToken ct)
    {
        var partidas = captura.Partidas ?? [];
        if (partidas.Count > Maximo)
        {
            return ErrorDeValidacion.EnCampo("partidas", $"Una factura admite hasta {Maximo} partidas.");
        }

        var ids = partidas.Select(p => p?.ProductoId).OfType<Guid>().ToHashSet();
        var leidos = (await productos.ObtenerAsync(ids, ct)).ToDictionary(p => p.Id);
        var elegidos = partidas.Select(p => p?.ProductoId is { } id ? leidos.GetValueOrDefault(id) : null).ToList();
        if (EnSuPartida(elegidos.Select(p => RevisarProducto(p, guardada))) is { } sinProducto)
        {
            return sinProducto;
        }

        var retenciones = new RetencionesDeFactura(await empresa.ObtenerEmisorAsync(ct), captura.Receptor, captura.QuitarIsr);

        // Lo que no es un número se calcula como cero: el motor lo rechaza en su campo, junto con los demás errores.
        var datos = partidas.Select((p, i) => (
            Copia: ProductoDeFactura.De(elegidos[i]!, retenciones),
            Cantidad: MontoEnTexto.Leer(p!.Cantidad, Enteros, Decimales) ?? 0m,
            Precio: string.IsNullOrWhiteSpace(p.ValorUnitario)
                ? elegidos[i]!.PrecioUnitario
                : MontoEnTexto.Leer(p.ValorUnitario, Enteros, Decimales) ?? 0m,
            Descuento: Leer(p.Descuento))).ToList();
        var delTotal = Leer(captura.Descuento);
        var documento = calculadora.Calcular(
            [.. datos.Select(d => new PartidaPorCalcular(
                d.Cantidad, d.Precio, d.Copia.ObjetoImp, d.Copia.Traslados, d.Copia.Retenciones, d.Descuento))],
            delTotal);
        if (documento.Error is { } noCalculable)
        {
            return noCalculable;
        }

        var exigenPermiso = ErrorDeValidacion.Unir(
            EnSuPartida(datos.Select((d, i) => ErrorDeValidacion.Unir(
                RevisarPrecio(elegidos[i]!, d.Precio, guardada),
                d.Descuento is null
                || guardada?.Partidas.Any(p => p.ProductoId == elegidos[i]!.Id && p.DescuentoPropio == d.Descuento) == true
                    ? null
                    : SinPermisoDeDescuento()))),
            delTotal is null || guardada?.DescuentoDelTotal == delTotal ? null : SinPermisoDeDescuento());
        if (exigenPermiso is not null && !await permisos.PuedeAsync(Permiso.De(PermisoComercial.CambiarPrecios), ct))
        {
            return exigenPermiso;
        }

        return new PartidasPreparadas(
            [.. datos.Select((d, i) => new DatosDePartida(d.Copia, d.Cantidad, d.Precio, documento.Valor.Partidas[i], d.Descuento))],
            documento.Valor,
            elegidos.Any(p => retenciones.TocaIsr(p!)),
            delTotal);
    }

    /// <summary>Lo que no es un número se lee como cero, que el motor rechaza en su campo; vacío es sin descuento.</summary>
    private static DescuentoPorCalcular? Leer(DescuentoCapturado? descuento) =>
        string.IsNullOrWhiteSpace(descuento?.Valor)
            ? null
            : new DescuentoPorCalcular(descuento.Tipo, MontoEnTexto.Leer(descuento.Valor, Enteros, Decimales) ?? 0m);

    /// <summary>Un descuento baja el precio: lo da quien puede cambiarlo.</summary>
    private static ErrorDeValidacion SinPermisoDeDescuento() =>
        ErrorDeValidacion.EnCampo("descuento", "Para dar descuentos necesitas el permiso Cambiar precios.");

    private static ErrorDeValidacion? EnSuPartida(IEnumerable<ErrorDeValidacion?> errores) =>
        ErrorDeValidacion.Unir([.. errores.Select((e, i) => e?.Dentro($"partidas.{i}"))]);

    private static ErrorDeValidacion? RevisarProducto(ProductoDeEmpresa? producto, Factura? guardada) =>
        producto switch
        {
            null => ErrorDeValidacion.EnCampo("productoId", "Elige un producto o servicio del catálogo."),
            { Activo: false } when guardada?.Partidas.Any(p => p.ProductoId == producto.Id) != true =>
                ErrorDeValidacion.EnCampo("productoId", $"{producto.Descripcion} está dado de baja. Elige otro."),
            _ => null,
        };

    /// <summary>El error de quien no puede cambiar precios, o null si es el del catálogo o el que ya tenía la factura.</summary>
    private static ErrorDeValidacion? RevisarPrecio(ProductoDeEmpresa producto, decimal precio, Factura? guardada) =>
        precio == producto.PrecioUnitario
        || guardada?.Partidas.Any(p => p.ProductoId == producto.Id && p.ValorUnitario == precio) == true
            ? null
            : ErrorDeValidacion.EnCampo(
                "valorUnitario",
                $"El precio del catálogo es {MontoEnTexto.Escribir(producto.PrecioUnitario)}. Para usar otro necesitas el permiso "
                + "Cambiar precios.");
}
