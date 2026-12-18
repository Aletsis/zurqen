using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Permisos;

namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>Los permisos del Núcleo como <see cref="Permiso"/>, para leer las pruebas por nombre (S2, D9).</summary>
public static class PermisosDelNucleo
{
    public static readonly Permiso ConfigurarEmpresa = Permiso.De(PermisoDelNucleo.ConfigurarEmpresa);
    public static readonly Permiso ConfigurarCertificados = Permiso.De(PermisoDelNucleo.ConfigurarCertificados);
    public static readonly Permiso AdministrarUsuarios = Permiso.De(PermisoDelNucleo.AdministrarUsuarios);
    public static readonly Permiso EditarDatosDePersonas = Permiso.De(PermisoDelNucleo.EditarDatosDePersonas);
    public static readonly Permiso ConfigurarPermisos = Permiso.De(PermisoDelNucleo.ConfigurarPermisos);
    public static readonly Permiso AdministrarModulos = Permiso.De(PermisoDelNucleo.AdministrarModulos);
    public static readonly Permiso VerBitacora = Permiso.De(PermisoDelNucleo.VerBitacora);
    public static readonly Permiso AdministrarSeries = Permiso.De(PermisoDelNucleo.AdministrarSeries);
    public static readonly Permiso VerFacturas = Permiso.De(PermisoDelNucleo.VerFacturas);
    public static readonly Permiso Timbrar = Permiso.De(PermisoDelNucleo.Timbrar);
    public static readonly Permiso Cancelar = Permiso.De(PermisoDelNucleo.Cancelar);

    /// <summary>En el orden del catálogo (<see cref="DeclaracionesDelNucleo"/>), que es como salen en la sesión.</summary>
    public static IReadOnlyList<Permiso> Todos { get; } = DeclaracionesDelNucleo.Todas.Select(d => d.Permiso).ToList();

    /// <summary>Un catálogo con solo el Núcleo, como el que arma el host.</summary>
    public static CatalogoDePermisos Catalogo { get; } =
        CatalogoDePermisos.De([new PermisosDeModulo("nucleo", true, DeclaracionesDelNucleo.Todas)]);
}
