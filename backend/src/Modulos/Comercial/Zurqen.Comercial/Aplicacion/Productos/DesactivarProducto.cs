using Zurqen.Comercial.Dominio.Bitacora;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Comercial.Aplicacion.Productos;

/// <summary>Baja lógica de un producto (RF-COM-03): deja de listarse y los documentos que lo usaron lo conservan.</summary>
public sealed record DesactivarProducto(Guid Id);

public sealed class DesactivarProductoManejador(
    IProductosRepositorio productos, IBitacora bitacora, IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<DesactivarProducto, SinContenido>
{
    public async Task<Resultado<SinContenido>> ManejarAsync(DesactivarProducto comando, CancellationToken ct)
    {
        if (await productos.ObtenerActivoParaCambiarAsync(comando.Id, ct) is not { } producto)
        {
            return ErroresDeProductos.NoExiste();
        }

        var antes = ProductoEnBitacora.De(producto);
        producto.Desactivar();
        bitacora.Registrar(
            AccionesComerciales.ProductoDesactivado,
            AccionesComerciales.EntidadProducto,
            producto.Id,
            antes,
            ProductoEnBitacora.De(producto));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : SinContenido.Valor;
    }
}
