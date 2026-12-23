using Zurqen.Comercial.Dominio.Bitacora;
using Zurqen.Comercial.Dominio.Productos;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Comercial.Aplicacion.Productos;

/// <summary>Alta de un producto o servicio en la empresa activa (RF-COM-03).</summary>
public sealed record CrearProducto(ProductoCapturado Datos);

public sealed class CrearProductoManejador(
    IProductosRepositorio productos,
    ICatalogosSat catalogos,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj)
    : IManejador<CrearProducto, ProductoDto>
{
    public async Task<Resultado<ProductoDto>> ManejarAsync(CrearProducto comando, CancellationToken ct)
    {
        var capturado = comando.Datos.Validar();
        if (capturado.Error is { } invalidos)
        {
            return invalidos;
        }

        var (datos, precio) = capturado.Valor;
        if (await catalogos.RevisarAsync(datos, reloj, ct) is { } noVigentes)
        {
            return noVigentes;
        }

        var nuevo = Producto.Crear(datos, precio);
        productos.Agregar(nuevo);
        bitacora.Registrar(
            AccionesComerciales.ProductoCreado,
            AccionesComerciales.EntidadProducto,
            nuevo.Id,
            null,
            ProductoEnBitacora.De(nuevo));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : ProductoDto.De(nuevo);
    }
}
