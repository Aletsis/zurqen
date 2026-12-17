using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Funciones;

namespace Zurqen.Nucleo.Dominio.Permisos;

/// <summary>Un permiso de una función tal como lo ve la pantalla: su valor, el de la plantilla y si tiene candado.</summary>
public sealed record PermisoDeFuncion(Permiso Permiso, bool Concedido, bool Predeterminado, bool ConCandado);

/// <summary>
/// Matriz efectiva de una empresa (RF-NUC-03; S1, D5): cada función tiene los permisos de su plantilla más los ajustes
/// que guardó la empresa. Solo cuentan los permisos disponibles en la empresa: los de los módulos base y los de sus
/// módulos activos (RF-NUC-13). Los candados no se pueden quitar: la función de Dirección siempre conserva los permisos
/// para configurar la empresa, sus certificados, los usuarios, los permisos y los módulos, para que nadie quede fuera.
/// </summary>
public sealed class MatrizDePermisos
{
    /// <summary>Permisos que la función de Dirección no puede perder (S1, "Respuestas de Dirección"; RF-NUC-13).</summary>
    public static readonly IReadOnlySet<Permiso> CandadosDeDireccion = new[]
    {
        PermisoDelNucleo.ConfigurarEmpresa,
        PermisoDelNucleo.ConfigurarCertificados,
        PermisoDelNucleo.AdministrarUsuarios,
        PermisoDelNucleo.ConfigurarPermisos,
        PermisoDelNucleo.AdministrarModulos,
    }.Select(Permiso.De).ToHashSet();

    private readonly Dictionary<Permiso, DeclaracionDePermiso> disponibles;

    private readonly Dictionary<(Guid Funcion, Permiso Permiso), bool> ajustes = [];

    private readonly Dictionary<Guid, Funcion> porId;

    private MatrizDePermisos(
        IReadOnlyList<DeclaracionDePermiso> disponibles,
        IEnumerable<Funcion> funciones,
        IEnumerable<AjusteDePermiso> ajustesGuardados)
    {
        Permisos = disponibles.Select(d => d.Permiso).ToList();
        this.disponibles = disponibles.ToDictionary(d => d.Permiso);
        Funciones = Funcion.EnOrden(funciones);
        porId = Funciones.ToDictionary(f => f.Id);

        // Un ajuste de un permiso que no está disponible (de un módulo inactivo o retirado) se ignora, pero sigue
        // guardado: vuelve a contar si el módulo se reactiva.
        foreach (var ajuste in ajustesGuardados)
        {
            var permiso = new Permiso(ajuste.Permiso);
            if (porId.ContainsKey(ajuste.FuncionId) && this.disponibles.ContainsKey(permiso))
            {
                ajustes[(ajuste.FuncionId, permiso)] = ajuste.Concedido;
            }
        }
    }

    /// <summary>Los permisos disponibles en la empresa, en el orden del catálogo.</summary>
    public IReadOnlyList<Permiso> Permisos { get; }

    /// <summary>Las funciones de la empresa, en <see cref="Funcion.EnOrden"/>.</summary>
    public IReadOnlyList<Funcion> Funciones { get; }

    /// <summary>
    /// <paramref name="disponibles"/> sale de <see cref="CatalogoDePermisos.Disponibles"/>. Las funciones y los ajustes
    /// deben ser de la misma empresa (los lee la RLS de la empresa activa).
    /// </summary>
    public static MatrizDePermisos De(
        IReadOnlyList<DeclaracionDePermiso> disponibles,
        IEnumerable<Funcion> funciones,
        IEnumerable<AjusteDePermiso> ajustes) =>
        new(disponibles, funciones, ajustes);

    public static bool TieneCandado(Funcion funcion, Permiso permiso) =>
        funcion.EsDireccion && CandadosDeDireccion.Contains(permiso);

    /// <summary>Si el permiso está disponible en la empresa.</summary>
    public bool Existe(Permiso permiso) => disponibles.ContainsKey(permiso);

    /// <summary>
    /// Lo que la plantilla da sin ajustes: Dirección todo, las demás lo que declaró el módulo del permiso, y una
    /// función sin plantilla nada.
    /// </summary>
    public bool Predeterminado(Plantilla? plantilla, Permiso permiso) =>
        disponibles.TryGetValue(permiso, out var declaracion) && plantilla switch
        {
            Plantilla.Direccion => true,
            Plantilla.Administracion => declaracion.PorOmision.HasFlag(PlantillasConPermiso.Administracion),
            Plantilla.Ventas => declaracion.PorOmision.HasFlag(PlantillasConPermiso.Ventas),
            _ => false,
        };

    public Funcion? Buscar(Guid funcionId) => porId.GetValueOrDefault(funcionId);

    public bool Concede(Funcion funcion, Permiso permiso) =>
        Existe(permiso)
        && (TieneCandado(funcion, permiso)
            || ajustes.GetValueOrDefault((funcion.Id, permiso), Predeterminado(funcion.Plantilla, permiso)));

    /// <summary>En el orden del catálogo.</summary>
    public IReadOnlyList<Permiso> PermisosDe(Funcion funcion) => Permisos.Where(p => Concede(funcion, p)).ToList();

    /// <summary>
    /// Una persona con varias funciones tiene la suma de sus permisos, en el orden del catálogo. Un id que no es de una
    /// función de la empresa no da nada.
    /// </summary>
    public IReadOnlyList<Permiso> PermisosDe(IEnumerable<Guid> funcionIds)
    {
        var funciones = funcionIds.Select(Buscar).OfType<Funcion>().ToList();
        return Permisos.Where(p => funciones.Exists(f => Concede(f, p))).ToList();
    }

    /// <summary>Basta una de sus funciones para que el segundo factor sea obligatorio (RF-NUC-02, S1 D6).</summary>
    public bool ExigeSegundoFactor(IEnumerable<Guid> funcionIds) =>
        funcionIds.Select(Buscar).OfType<Funcion>().Any(f => f.SegundoFactorObligatorio);

    /// <summary>Cada permiso disponible de la función, en el orden del catálogo.</summary>
    public IReadOnlyList<PermisoDeFuncion> Detalle(Funcion funcion) =>
        Permisos
            .Select(p => new PermisoDeFuncion(
                p, Concede(funcion, p), Predeterminado(funcion.Plantilla, p), TieneCandado(funcion, p)))
            .ToList();

    /// <summary>
    /// Los ajustes que guarda la empresa para que la función tenga exactamente <paramref name="deseados"/> entre los
    /// permisos disponibles: solo lo que difiere de su plantilla. Falla con 422 si quita un candado.
    /// </summary>
    public Resultado<IReadOnlyList<AjusteDePermiso>> AjustesPara(Funcion funcion, IReadOnlySet<Permiso> deseados)
    {
        if (CandadosDeDireccion.Any(p => TieneCandado(funcion, p) && !deseados.Contains(p)))
        {
            return new ErrorDeRegla(MensajesDePermisos.CandadoDePermiso);
        }

        return Permisos
            .Where(p => deseados.Contains(p) != Predeterminado(funcion.Plantilla, p))
            .Select(p => AjusteDePermiso.Crear(funcion.Id, p, deseados.Contains(p)))
            .ToList();
    }
}
