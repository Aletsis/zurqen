using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Permisos;

/// <summary>Los permisos que publica un módulo en su manifiesto.</summary>
/// <param name="EsBase">Los permisos de un módulo base cuentan en todas las empresas.</param>
public sealed record PermisosDeModulo(string Modulo, bool EsBase, IReadOnlyList<DeclaracionDePermiso> Permisos);

/// <summary>
/// Todos los permisos de la plataforma, armados con los manifiestos de los módulos que compone el host (RF-NUC-03,
/// RNF-MAN-03; S2, D9). El Núcleo no conoce los permisos de otros módulos: solo los junta. En el orden de los
/// módulos y, dentro de cada uno, en el que los declaró.
/// </summary>
public sealed class CatalogoDePermisos
{
    private readonly IReadOnlyList<PermisosDeModulo> modulos;

    private CatalogoDePermisos(IReadOnlyList<PermisosDeModulo> modulos)
    {
        this.modulos = modulos;
    }

    public static CatalogoDePermisos De(IEnumerable<PermisosDeModulo> modulos)
    {
        var lista = modulos.ToList();
        if (lista.SelectMany(m => m.Permisos).GroupBy(d => d.Permiso).FirstOrDefault(g => g.Count() > 1) is { } repetido)
        {
            throw new InvalidOperationException($"El permiso {repetido.Key} está declarado más de una vez.");
        }

        return new CatalogoDePermisos(lista);
    }

    /// <summary>Los de todos los módulos, activos o no.</summary>
    public IReadOnlyList<DeclaracionDePermiso> Todos => modulos.SelectMany(m => m.Permisos).ToList();

    /// <summary>
    /// Los que cuentan en una empresa: los de los módulos base y los de <paramref name="modulosActivos"/>. Los de un
    /// módulo inactivo no se muestran ni se conceden (RF-NUC-13).
    /// </summary>
    public IReadOnlyList<DeclaracionDePermiso> Disponibles(IReadOnlySet<string> modulosActivos) =>
        modulos.Where(m => m.EsBase || modulosActivos.Contains(m.Modulo)).SelectMany(m => m.Permisos).ToList();
}
