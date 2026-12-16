namespace Zurqen.Nucleo.Dominio.Usuarios;

/// <summary>
/// Quién debe tener segundo factor (RF-NUC-02, S1 D6): Dirección siempre, sin que nadie pueda quitarlo; Ventas y
/// Administración, si la empresa lo exige para esa función. Cualquier persona puede activarlo aunque no se le exija.
/// </summary>
public static class ReglaDeSegundoFactor
{
    /// <summary>
    /// Sin ajustes de la empresa: solo Dirección lo exige. Los ajustes por función llegan con la pantalla de
    /// Funciones y permisos (S1, PR 6).
    /// </summary>
    public static readonly IReadOnlySet<Funcion> SinAjustes = new HashSet<Funcion>();

    public static bool EsObligatorio(IEnumerable<Funcion> funciones, IReadOnlySet<Funcion> exigidasPorLaEmpresa) =>
        funciones.Any(f => f == Funcion.Direccion || exigidasPorLaEmpresa.Contains(f));

    /// <summary>La persona debe activarlo antes de usar el resto de ZURQEN.</summary>
    public static bool DebeActivar(Usuario usuario, Membresia membresia, IReadOnlySet<Funcion> exigidasPorLaEmpresa) =>
        !usuario.SegundoFactorActivo && EsObligatorio(membresia.Funciones, exigidasPorLaEmpresa);
}
