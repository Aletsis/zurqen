using Zurqen.Comercial.Dominio.Bitacora;
using Zurqen.Comercial.Dominio.Productos;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Comercial.Aplicacion.Productos;

/// <summary>
/// Cambia solo el precio de un producto activo (RF-COM-03). Va aparte de <see cref="EditarProducto"/> porque quien cambia
/// precios no siempre puede cambiar lo demás, ni al revés (RF-NUC-03).
/// </summary>
public sealed record CambiarPrecio(Guid Id, string? PrecioUnitario);

/// <summary>Lo ya emitido no cambia. Si el precio es el mismo, no guarda ni registra.</summary>
public sealed class CambiarPrecioManejador(
    IProductosRepositorio productos, IBitacora bitacora, IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<CambiarPrecio, ProductoDto>
{
    public async Task<Resultado<ProductoDto>> ManejarAsync(CambiarPrecio comando, CancellationToken ct)
    {
        var precio = PrecioDeProducto.Crear(comando.PrecioUnitario);
        if (precio.Error is { } invalido)
        {
            return invalido;
        }

        if (await productos.ObtenerActivoParaCambiarAsync(comando.Id, ct) is not { } producto)
        {
            return ErroresDeProductos.NoExiste();
        }

        var antes = ProductoEnBitacora.De(producto);
        if (!producto.CambiarPrecio(precio.Valor))
        {
            return ProductoDto.De(producto);
        }

        bitacora.Registrar(
            AccionesComerciales.ProductoConPrecioCambiado,
            AccionesComerciales.EntidadProducto,
            producto.Id,
            antes,
            ProductoEnBitacora.De(producto));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : ProductoDto.De(producto);
    }
}
