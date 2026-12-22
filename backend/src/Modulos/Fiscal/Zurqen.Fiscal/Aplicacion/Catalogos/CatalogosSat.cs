using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Fiscal.Aplicacion.Catalogos;

/// <summary>Implementación de <see cref="ICatalogosSat"/> que Fiscal ofrece a los demás módulos (S2, D2).</summary>
public sealed class CatalogosSat(IConsultaDeCatalogos consulta) : ICatalogosSat
{
    public async Task<ClaveSat?> ObtenerVigenteAsync(
        CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct) =>
        (await ListarVigentesAsync(catalogo, clave, fecha, ct)).FirstOrDefault();

    public async Task<IReadOnlyList<ClaveSat>> ListarVigentesAsync(
        CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(clave)
            ? []
            : [.. (await consulta.ObtenerVigentesAsync(catalogo, clave.Trim(), fecha, ct)).Select(c => c.AClaveSat())];
}
