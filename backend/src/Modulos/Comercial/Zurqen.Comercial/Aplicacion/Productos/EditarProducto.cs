using Zurqen.Comercial.Dominio.Bitacora;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Comercial.Aplicacion.Productos;

/// <summary>Cambia los datos de un producto activo, salvo su precio (RF-COM-03; <see cref="CambiarPrecio"/>).</summary>
public sealed record EditarProducto(Guid Id, CambiosDeProducto Datos);

/// <summary>Lo ya emitido no cambia. Si nada cambia, no guarda ni registra.</summary>
public sealed class EditarProductoManejador(
    IProductosRepositorio productos,
    ICatalogosSat catalogos,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj)
    : IManejador<EditarProducto, ProductoDto>
{
    public async Task<Resultado<ProductoDto>> ManejarAsync(EditarProducto comando, CancellationToken ct)
    {
        var datos = comando.Datos.Validar();
        if (datos.Error is { } invalidos)
        {
            return invalidos;
        }

        if (await productos.ObtenerActivoParaCambiarAsync(comando.Id, ct) is not { } producto)
        {
            return ErroresDeProductos.NoExiste();
        }

        if (await catalogos.RevisarAsync(datos.Valor, reloj, ct) is { } noVigentes)
        {
            return noVigentes;
        }

        var antes = ProductoEnBitacora.De(producto);
        if (!producto.Editar(datos.Valor))
        {
            return ProductoDto.De(producto);
        }

        bitacora.Registrar(
            AccionesComerciales.ProductoEditado,
            AccionesComerciales.EntidadProducto,
            producto.Id,
            antes,
            ProductoEnBitacora.De(producto));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : ProductoDto.De(producto);
    }
}
