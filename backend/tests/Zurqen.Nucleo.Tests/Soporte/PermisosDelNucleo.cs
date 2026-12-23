using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Permisos;

namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>Los permisos del Núcleo, y tres de otro módulo, como <see cref="Permiso"/>, para leer las pruebas por nombre (S2, D9).</summary>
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

    /// <summary>De otro módulo, como si la empresa lo tuviera activo: el Núcleo no conoce los de Facturación.</summary>
    public static readonly Permiso VerFacturas = new("VerFacturas");
    public static readonly Permiso Timbrar = new("Timbrar");
    public static readonly Permiso Cancelar = new("Cancelar");

    private static readonly IReadOnlyList<DeclaracionDePermiso> DeOtroModulo =
        [.. new[] { VerFacturas, Timbrar, Cancelar }.Select(p => new DeclaracionDePermiso(
            p, "Facturación", p.Nombre, "De prueba.", PlantillasConPermiso.Administracion))];

    /// <summary>Las del Núcleo y las del otro módulo, en el orden del catálogo, que es como salen en la sesión.</summary>
    public static IReadOnlyList<DeclaracionDePermiso> Declaraciones { get; } = [.. DeclaracionesDelNucleo.Todas, .. DeOtroModulo];

    public static IReadOnlyList<Permiso> Todos { get; } = Declaraciones.Select(d => d.Permiso).ToList();

    /// <summary>El catálogo que arma el host con los dos módulos.</summary>
    public static CatalogoDePermisos Catalogo { get; } = CatalogoDePermisos.De(
    [
        new PermisosDeModulo("nucleo", true, DeclaracionesDelNucleo.Todas),
        new PermisosDeModulo("facturacion", false, DeOtroModulo),
    ]);
}
