using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Compartido.Aplicacion.CatalogosSat;

/// <summary>
/// Consulta de los catálogos del SAT para los módulos que no son Fiscal (S2, D2): el Núcleo valida el régimen y el código
/// postal de la empresa, Comercial los de sus clientes y productos. La implementa Fiscal y la componen los hosts; así el
/// Núcleo no depende de Fiscal (regla 4).
/// </summary>
public interface ICatalogosSat
{
    /// <summary>
    /// La clave vigente en <paramref name="fecha"/>, o null si no existe o no está vigente ese día. En
    /// <see cref="CatalogoSat.TasaOCuota"/>, donde varias filas comparten clave, regresa la primera.
    /// </summary>
    Task<ClaveSat?> ObtenerVigenteAsync(CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct);

    /// <summary>
    /// Todas las filas con esa clave vigentes en <paramref name="fecha"/>; vacía si no hay. Para
    /// <see cref="CatalogoSat.TasaOCuota"/>: los atributos de cada fila dicen de qué impuesto es.
    /// </summary>
    Task<IReadOnlyList<ClaveSat>> ListarVigentesAsync(
        CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct);
}
