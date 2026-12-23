using Zurqen.Comercial.Contratos.Permisos;
using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Fiscal.Contratos.Impuestos;
using Zurqen.Nucleo.Contratos.Permisos;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>Las partidas con sus importes ya calculados.</summary>
public sealed record PartidasPreparadas(IReadOnlyList<DatosDePartida> Partidas, DocumentoCalculado Documento);

/// <summary>
/// De lo que se captura a lo que se guarda: lee los productos, propone su precio y calcula con el motor (RF-FAC-01). Los errores
/// van en su partida, "partidas.0.cantidad".
/// </summary>
public sealed class PreparacionDePartidas(
    IConsultaProductos productos, ICalculadoraDeImpuestos calculadora, IPermisosDeLaSesion permisos)
{
    /// <summary>Más que las de cualquier factura real; evita calcular listas sin fin.</summary>
    public const int Maximo = 500;

    private const int Enteros = 12;
    private const int Decimales = 6;

    /// <param name="capturadas">Las que se quieren guardar o calcular.</param>
    /// <param name="guardada">
    /// La factura que se edita: sus productos se admiten aunque ya estén dados de baja, y sus precios, aunque el catálogo haya
    /// cambiado.
    /// </param>
    public async Task<Resultado<PartidasPreparadas>> PrepararAsync(
        IReadOnlyList<PartidaCapturada?>? capturadas, Factura? guardada, CancellationToken ct)
    {
        var partidas = capturadas ?? [];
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

        // Lo que no es un número se calcula como cero: el motor lo rechaza en su campo, junto con los demás errores.
        var datos = partidas.Select((p, i) => (
            Copia: ProductoDeFactura.De(elegidos[i]!),
            Cantidad: MontoEnTexto.Leer(p!.Cantidad, Enteros, Decimales) ?? 0m,
            Precio: string.IsNullOrWhiteSpace(p.ValorUnitario)
                ? elegidos[i]!.PrecioUnitario
                : MontoEnTexto.Leer(p.ValorUnitario, Enteros, Decimales) ?? 0m)).ToList();
        var documento = calculadora.Calcular(
            [.. datos.Select(d => new PartidaPorCalcular(
                d.Cantidad, d.Precio, d.Copia.ObjetoImp, d.Copia.Traslados, d.Copia.Retenciones))]);
        if (documento.Error is { } noCalculable)
        {
            return noCalculable;
        }

        var cambiados = datos.Select((d, i) => RevisarPrecio(elegidos[i]!, d.Precio, guardada)).ToList();
        if (EnSuPartida(cambiados) is { } precios
            && !await permisos.PuedeAsync(Permiso.De(PermisoComercial.CambiarPrecios), ct))
        {
            return precios;
        }

        return new PartidasPreparadas(
            [.. datos.Select((d, i) => new DatosDePartida(d.Copia, d.Cantidad, d.Precio, documento.Valor.Partidas[i]))],
            documento.Valor);
    }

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
