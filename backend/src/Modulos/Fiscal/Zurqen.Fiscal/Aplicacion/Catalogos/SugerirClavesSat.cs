using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Fiscal.Aplicacion.Catalogos;

/// <summary>Las claves vigentes hoy que más se parecen a lo que escribe la persona.</summary>
public sealed record SugerirClavesSat(CatalogoSat Catalogo, string? Buscar);

/// <summary>
/// RF-FIS-01: lo que muestra un selector con búsqueda. El listado (<see cref="ListarClavesSat"/>) va en el orden del SAT, y
/// en los catálogos largos deja lejos lo más común: "metro" tiene cientos de unidades antes que MTR.
/// </summary>
public sealed class SugerirClavesSatManejador(IConsultaDeCatalogos consulta, TimeProvider reloj)
    : IManejador<SugerirClavesSat, IReadOnlyList<ClaveSat>>
{
    public const int Maximo = 20;

    public async Task<Resultado<IReadOnlyList<ClaveSat>>> ManejarAsync(SugerirClavesSat solicitud, CancellationToken ct)
    {
        var texto = TextoDeBusqueda.Normalizar(solicitud.Buscar);
        if (texto.Length is 0 or > ListarClavesSatManejador.LargoMaximoDeBusqueda)
        {
            return ErrorDeValidacion.EnCampo(
                "buscar", $"Escribe qué buscar, con hasta {ListarClavesSatManejador.LargoMaximoDeBusqueda} caracteres.");
        }

        var claves = await consulta.SugerirAsync(solicitud.Catalogo, texto, FechaDeMexico.Hoy(reloj), Maximo, ct);
        return claves.Select(c => c.AClaveSat()).ToList();
    }
}
