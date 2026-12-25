using Zurqen.Comercial.Dominio.Productos;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Comercial.Aplicacion.Productos;

/// <param name="NumeroIdentificacion">El código con que lo maneja la empresa.</param>
/// <param name="PrecioUnitario">En pesos, antes de impuestos, como texto: "1234.50".</param>
/// <param name="Iva">El que se propone; null si el objeto de impuesto no es 02.</param>
/// <param name="RetencionDeIva">La que hace un cliente que es persona moral.</param>
public sealed record ProductoDto(
    Guid Id,
    string Descripcion,
    string? NumeroIdentificacion,
    string ClaveProdServ,
    string ClaveUnidad,
    string PrecioUnitario,
    string ObjetoImp,
    IvaPorDefecto? Iva,
    RetencionDeIva RetencionDeIva)
{
    internal static ProductoDto De(Producto p) =>
        new(
            p.Id,
            p.Descripcion,
            p.NumeroIdentificacion,
            p.ClaveProdServ,
            p.ClaveUnidad,
            MontoEnTexto.Escribir(p.PrecioUnitario),
            p.ObjetoImp,
            p.Iva,
            p.RetencionDeIva);
}

/// <summary>El producto en la bitácora (RF-NUC-05).</summary>
public sealed record ProductoEnBitacora(
    string Descripcion,
    string? NumeroIdentificacion,
    string ClaveProdServ,
    string ClaveUnidad,
    string PrecioUnitario,
    string ObjetoImp,
    IvaPorDefecto? Iva,
    RetencionDeIva RetencionDeIva,
    bool Activo)
{
    internal static ProductoEnBitacora De(Producto p) =>
        new(
            p.Descripcion,
            p.NumeroIdentificacion,
            p.ClaveProdServ,
            p.ClaveUnidad,
            MontoEnTexto.Escribir(p.PrecioUnitario),
            p.ObjetoImp,
            p.Iva,
            p.RetencionDeIva,
            p.Activo);
}

/// <summary>Un producto o servicio como se captura en el alta.</summary>
/// <param name="PrecioUnitario">En pesos, antes de impuestos, como texto: "1234.50" o "1,234.50".</param>
/// <param name="Iva">Obligatorio si el objeto de impuesto es 02; con cualquier otro va null.</param>
/// <param name="RetencionDeIva">La que hace un cliente que es persona moral; exige IVA de 16 % o de 8 %.</param>
public sealed record ProductoCapturado(
    string? Descripcion,
    string? NumeroIdentificacion,
    string? ClaveProdServ,
    string? ClaveUnidad,
    string? PrecioUnitario,
    string? ObjetoImp,
    IvaPorDefecto? Iva,
    RetencionDeIva RetencionDeIva = RetencionDeIva.Ninguna)
{
    internal Resultado<(DatosDeProducto Datos, PrecioDeProducto Precio)> Validar()
    {
        var datos = DatosDeProducto.Crear(
            Descripcion, NumeroIdentificacion, ClaveProdServ, ClaveUnidad, ObjetoImp, Iva, RetencionDeIva);
        var precio = PrecioDeProducto.Crear(PrecioUnitario);
        return ErrorDeValidacion.Unir(datos.Error, precio.Error) is { } error
            ? error
            : (datos.Valor, precio.Valor);
    }
}

/// <summary>Lo que se cambia al editar un producto: todo menos el precio (<see cref="PrecioCapturado"/>).</summary>
/// <param name="Iva">Obligatorio si el objeto de impuesto es 02; con cualquier otro va null.</param>
/// <param name="RetencionDeIva">La que hace un cliente que es persona moral; exige IVA de 16 % o de 8 %.</param>
public sealed record CambiosDeProducto(
    string? Descripcion,
    string? NumeroIdentificacion,
    string? ClaveProdServ,
    string? ClaveUnidad,
    string? ObjetoImp,
    IvaPorDefecto? Iva,
    RetencionDeIva RetencionDeIva = RetencionDeIva.Ninguna)
{
    internal Resultado<DatosDeProducto> Validar() =>
        DatosDeProducto.Crear(Descripcion, NumeroIdentificacion, ClaveProdServ, ClaveUnidad, ObjetoImp, Iva, RetencionDeIva);
}

/// <param name="PrecioUnitario">En pesos, antes de impuestos, como texto: "1234.50" o "1,234.50".</param>
public sealed record PrecioCapturado(string? PrecioUnitario);

internal static class ErroresDeProductos
{
    public static ErrorNoEncontrado NoExiste() => new("El producto o servicio no existe.");
}

internal static class RevisionDeProductos
{
    /// <summary>Busca las claves y la tasa, vigentes hoy en el centro de México, y las revisa (S2, D2).</summary>
    public static async Task<ErrorDeValidacion?> RevisarAsync(
        this ICatalogosSat catalogos, DatosDeProducto datos, TimeProvider reloj, CancellationToken ct)
    {
        var hoy = FechaDeMexico.Hoy(reloj);
        return datos.RevisarEnCatalogos(
            await catalogos.ObtenerVigenteAsync(CatalogoSat.ClaveProdServ, datos.ClaveProdServ, hoy, ct),
            await catalogos.ObtenerVigenteAsync(CatalogoSat.ClaveUnidad, datos.ClaveUnidad, hoy, ct),
            await catalogos.ObtenerVigenteAsync(CatalogoSat.ObjetoImp, datos.ObjetoImp, hoy, ct),
            datos.Iva?.ClaveDeTasa() is { } tasa
                ? await catalogos.ListarVigentesAsync(CatalogoSat.TasaOCuota, tasa, hoy, ct)
                : []);
    }
}
