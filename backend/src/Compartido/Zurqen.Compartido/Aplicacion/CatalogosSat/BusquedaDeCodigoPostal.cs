using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Compartido.Aplicacion.CatalogosSat;

public static class BusquedaDeCodigoPostal
{
    /// <summary>
    /// El código postal en el catálogo del SAT, vigente hoy en el centro de México (S2, D2), para validar la dirección que
    /// lo lleva; null si no existe, no está vigente o no tiene la forma de un código postal (la dirección dice por qué).
    /// </summary>
    public static async Task<ClaveSat?> BuscarCodigoPostalAsync(
        this ICatalogosSat catalogos, string? codigoPostal, TimeProvider reloj, CancellationToken ct)
    {
        var cp = codigoPostal?.Trim() ?? string.Empty;
        return ReglasDeCodigoPostal.RevisarForma(cp) is null
            ? await catalogos.ObtenerVigenteAsync(CatalogoSat.CodigoPostal, cp, FechaDeMexico.Hoy(reloj), ct)
            : null;
    }
}
