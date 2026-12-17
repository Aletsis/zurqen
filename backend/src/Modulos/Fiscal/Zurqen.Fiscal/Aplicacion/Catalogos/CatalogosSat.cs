using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Fiscal.Aplicacion.Catalogos;

/// <summary>Implementación de <see cref="ICatalogosSat"/> que Fiscal ofrece a los demás módulos (S2, D2).</summary>
public sealed class CatalogosSat(IConsultaDeCatalogos consulta) : ICatalogosSat
{
    public async Task<ClaveSat?> ObtenerVigenteAsync(
        CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(clave))
        {
            return null;
        }

        var vigentes = await consulta.ObtenerVigentesAsync(catalogo, clave.Trim(), fecha, ct);
        return vigentes.Count > 0 ? vigentes[0].AClaveSat() : null;
    }
}
