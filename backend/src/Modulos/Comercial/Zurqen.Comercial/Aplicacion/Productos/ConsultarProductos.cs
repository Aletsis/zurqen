using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Aplicacion.Productos;

/// <summary>Productos y servicios activos de la empresa activa, en orden de alta (RF-COM-03).</summary>
/// <param name="Buscar">
/// Palabras que deben aparecer en el número de identificación, la descripción o la clave del SAT, sin importar acentos.
/// </param>
public sealed record ListarProductos(string? Buscar, string? Cursor, int? Limite);

public sealed class ListarProductosManejador(IProductosRepositorio productos)
    : IManejador<ListarProductos, Pagina<ProductoDto>>
{
    public const int LargoMaximoDeBusqueda = 100;

    public async Task<Resultado<Pagina<ProductoDto>>> ManejarAsync(ListarProductos consulta, CancellationToken ct)
    {
        var pagina = SolicitudDePagina.Crear(consulta.Cursor, consulta.Limite);
        var errorDeBusqueda = consulta.Buscar?.Length > LargoMaximoDeBusqueda
            ? ErrorDeValidacion.EnCampo("buscar", $"La búsqueda no puede pasar de {LargoMaximoDeBusqueda} caracteres.")
            : null;
        if (ErrorDeValidacion.Unir(pagina.Error, errorDeBusqueda) is { } error)
        {
            return error;
        }

        var leidos = await productos.ListarActivosAsync(TextoDeBusqueda.Palabras(consulta.Buscar), pagina.Valor, ct);
        return Pagina.Crear(leidos, pagina.Valor, ProductoDto.De);
    }
}

/// <summary>Lo que los demás módulos consultan de los productos.</summary>
public sealed class ConsultaProductos(IProductosRepositorio productos) : IConsultaProductos
{
    public async Task<IReadOnlyList<ProductoDeEmpresa>> ObtenerAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        [
            .. (await productos.ObtenerAsync(ids, ct)).Select(p => new ProductoDeEmpresa(
                p.Id,
                p.Descripcion,
                p.NumeroIdentificacion,
                p.ClaveProdServ,
                p.ClaveUnidad,
                p.PrecioUnitario,
                p.ObjetoImp,
                p.Impuestos,
                p.Activo,
                p.RetencionDeIva)),
        ];
}
