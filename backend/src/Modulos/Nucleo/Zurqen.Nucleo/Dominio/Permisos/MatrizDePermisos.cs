using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Funciones;

namespace Zurqen.Nucleo.Dominio.Permisos;

/// <summary>Un permiso de una función tal como lo ve la pantalla: su valor, el de la plantilla y si tiene candado.</summary>
public sealed record PermisoDeFuncion(Permiso Permiso, bool Concedido, bool Predeterminado, bool ConCandado);

/// <summary>
/// Matriz efectiva de una empresa (RF-NUC-03; S1, D5): cada función tiene los permisos de su plantilla más los ajustes
/// que guardó la empresa. Los candados no se pueden quitar: la función de Dirección siempre conserva los permisos para
/// configurar la empresa, sus certificados, los usuarios y los permisos, para que nadie quede fuera.
/// </summary>
public sealed class MatrizDePermisos
{
    /// <summary>Permisos que la función de Dirección no puede perder (S1, "Respuestas de Dirección").</summary>
    public static readonly IReadOnlySet<Permiso> CandadosDeDireccion = new HashSet<Permiso>
    {
        Permiso.ConfigurarEmpresa,
        Permiso.ConfigurarCertificados,
        Permiso.AdministrarUsuarios,
        Permiso.ConfigurarPermisos,
    };

    public static readonly IReadOnlyList<Permiso> Permisos = Enum.GetValues<Permiso>();

    /// <summary>Lo que la plantilla Administración tiene; Ventas no tiene ninguno de los permisos del S1.</summary>
    private static readonly IReadOnlySet<Permiso> DeAdministracion = new HashSet<Permiso>
    {
        Permiso.VerBitacora,
        Permiso.AdministrarSeries,
        Permiso.VerFacturas,
        Permiso.Timbrar,
        Permiso.Cancelar,
    };

    /// <summary>Solo nombres exactos: un número o un permiso retirado no es un ajuste que se aplique.</summary>
    private static readonly Dictionary<string, Permiso> PorNombre = Permisos
        .ToDictionary(p => p.ToString(), StringComparer.Ordinal);

    private readonly Dictionary<(Guid Funcion, Permiso Permiso), bool> ajustes = [];

    private readonly Dictionary<Guid, Funcion> porId;

    private MatrizDePermisos(IEnumerable<Funcion> funciones, IEnumerable<AjusteDePermiso> ajustesGuardados)
    {
        Funciones = Funcion.EnOrden(funciones);
        porId = Funciones.ToDictionary(f => f.Id);
        foreach (var ajuste in ajustesGuardados)
        {
            if (porId.ContainsKey(ajuste.FuncionId) && PorNombre.TryGetValue(ajuste.Permiso, out var permiso))
            {
                ajustes[(ajuste.FuncionId, permiso)] = ajuste.Concedido;
            }
        }
    }

    /// <summary>Las funciones de la empresa, en <see cref="Funcion.EnOrden"/>.</summary>
    public IReadOnlyList<Funcion> Funciones { get; }

    /// <summary>Las funciones y los ajustes deben ser de la misma empresa (los lee la RLS de la empresa activa).</summary>
    public static MatrizDePermisos De(IEnumerable<Funcion> funciones, IEnumerable<AjusteDePermiso> ajustes) =>
        new(funciones, ajustes);

    public static bool Predeterminado(Plantilla? plantilla, Permiso permiso) => plantilla switch
    {
        Plantilla.Direccion => true,
        Plantilla.Administracion => DeAdministracion.Contains(permiso),
        _ => false,
    };

    public static bool TieneCandado(Funcion funcion, Permiso permiso) =>
        funcion.EsDireccion && CandadosDeDireccion.Contains(permiso);

    public Funcion? Buscar(Guid funcionId) => porId.GetValueOrDefault(funcionId);

    public bool Concede(Funcion funcion, Permiso permiso) =>
        TieneCandado(funcion, permiso)
        || ajustes.GetValueOrDefault((funcion.Id, permiso), Predeterminado(funcion.Plantilla, permiso));

    public IReadOnlySet<Permiso> PermisosDe(Funcion funcion) => Permisos.Where(p => Concede(funcion, p)).ToHashSet();

    /// <summary>
    /// Una persona con varias funciones tiene la suma de sus permisos. Un id que no es de una función de la empresa no
    /// da nada.
    /// </summary>
    public IReadOnlySet<Permiso> PermisosDe(IEnumerable<Guid> funcionIds)
    {
        var funciones = funcionIds.Select(Buscar).OfType<Funcion>().ToList();
        return Permisos.Where(p => funciones.Exists(f => Concede(f, p))).ToHashSet();
    }

    /// <summary>Basta una de sus funciones para que el segundo factor sea obligatorio (RF-NUC-02, S1 D6).</summary>
    public bool ExigeSegundoFactor(IEnumerable<Guid> funcionIds) =>
        funcionIds.Select(Buscar).OfType<Funcion>().Any(f => f.SegundoFactorObligatorio);

    /// <summary>Cada permiso de la función, en el orden de <see cref="Permiso"/>.</summary>
    public IReadOnlyList<PermisoDeFuncion> Detalle(Funcion funcion) =>
        Permisos
            .Select(p => new PermisoDeFuncion(
                p, Concede(funcion, p), Predeterminado(funcion.Plantilla, p), TieneCandado(funcion, p)))
            .ToList();

    /// <summary>
    /// Los ajustes que guarda la empresa para que la función tenga exactamente <paramref name="deseados"/>: solo lo
    /// que difiere de su plantilla. Falla con 422 si quita un candado.
    /// </summary>
    public static Resultado<IReadOnlyList<AjusteDePermiso>> AjustesPara(Funcion funcion, IReadOnlySet<Permiso> deseados)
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
