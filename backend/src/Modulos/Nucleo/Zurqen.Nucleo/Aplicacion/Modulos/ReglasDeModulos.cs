using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Aplicacion.Modulos;

/// <summary>
/// RF-NUC-13: qué módulos puede activar o desactivar una empresa, según los manifiestos que compone el host. Un módulo
/// se activa con sus dependencias activas y no se desactiva mientras otro activo dependa de él; los base siempre están
/// activos.
/// </summary>
public sealed class ReglasDeModulos(IReadOnlyList<ManifiestoDeModulo> manifiestos)
{
    /// <summary>Los manifiestos en el orden en que el host compone los módulos.</summary>
    public IReadOnlyList<ManifiestoDeModulo> Manifiestos { get; } = manifiestos;

    public ManifiestoDeModulo? Buscar(string clave) => Manifiestos.FirstOrDefault(m => m.Clave == clave);

    /// <summary>
    /// Las claves activas, en el orden de composición: las base y las de <paramref name="activadas"/> que el host
    /// compone (una clave guardada de un módulo que ya no existe no cuenta).
    /// </summary>
    public IReadOnlyList<string> Activos(IEnumerable<string> activadas)
    {
        var guardadas = activadas.ToHashSet();
        return Manifiestos.Where(m => m.EsBase || guardadas.Contains(m.Clave)).Select(m => m.Clave).ToList();
    }

    /// <summary>
    /// Los módulos que no son base con los que nace una empresa (<c>crear-empresa-inicial --modulos</c>), en el orden de
    /// composición. Todos deben existir y venir con sus dependencias: no se agregan solas.
    /// </summary>
    /// <param name="claves">Claves separadas por comas; vacío si la empresa nace solo con los módulos base.</param>
    public Resultado<IReadOnlyList<ManifiestoDeModulo>> ParaEmpresaNueva(string? claves)
    {
        var pedidas = (claves ?? string.Empty)
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(c => c.ToLowerInvariant())
            .ToHashSet();
        var activos = Activos(pedidas);
        var elegidos = Manifiestos.Where(m => !m.EsBase && pedidas.Contains(m.Clave)).ToList();
        var problemas = pedidas.Where(c => Buscar(c) is null).Select(MensajesDeModulos.NoExiste)
            .Concat(elegidos.Select(m => ValidarCambio(m, true, activos)?.Mensaje).OfType<string>())
            .ToArray();
        return problemas.Length == 0
            ? elegidos
            : new ErrorDeValidacion(new Dictionary<string, string[]> { ["modulos"] = problemas });
    }

    /// <summary>
    /// Null si el cambio procede. <paramref name="activos"/> son las claves activas antes del cambio, incluidas las base.
    /// </summary>
    public Error? ValidarCambio(ManifiestoDeModulo modulo, bool activar, IReadOnlyCollection<string> activos)
    {
        if (modulo.EsBase)
        {
            return activar ? null : new ErrorDeRegla(MensajesDeModulos.EsBase(modulo.Nombre));
        }

        if (activar)
        {
            var faltan = modulo.Dependencias.Where(d => !activos.Contains(d)).ToList();
            return faltan.Count == 0 ? null : new ErrorDeRegla(MensajesDeModulos.FaltanDependencias(modulo.Nombre, Nombres(faltan)));
        }

        var dependientes = Manifiestos
            .Where(m => activos.Contains(m.Clave) && m.Dependencias.Contains(modulo.Clave))
            .Select(m => m.Clave)
            .ToList();
        return dependientes.Count == 0
            ? null
            : new ErrorDeRegla(MensajesDeModulos.TieneDependientes(modulo.Nombre, Nombres(dependientes)));
    }

    private string Nombres(IEnumerable<string> claves) => string.Join(", ", claves.Select(c => Buscar(c)!.Nombre));
}

public static class MensajesDeModulos
{
    public const string NoContratado =
        "Tu plan no incluye este módulo. Agrégalo a tu plan para poder activarlo.";

    public const string CambioSimultaneo =
        "Otra persona cambió los módulos al mismo tiempo. Vuelve a cargarlos e inténtalo de nuevo.";

    public const string IndicaActivo = "Indica si el módulo queda activo.";

    public static string NoExiste(string clave) => $"No existe el módulo {clave}.";

    public static string Inactivo(string nombre) =>
        $"El módulo {nombre} no está activo en esta empresa. Pide a Dirección que lo active en Configuración › Módulos.";

    public static string EsBase(string nombre) => $"{nombre} es un módulo base: siempre está activo.";

    public static string FaltanDependencias(string nombre, string faltan) =>
        $"Para activar {nombre} primero activa: {faltan}.";

    public static string TieneDependientes(string nombre, string dependientes) =>
        $"Para desactivar {nombre} primero desactiva: {dependientes}.";
}
