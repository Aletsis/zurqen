using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Permisos;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>
/// RF-NUC-03: la pantalla dibuja los permisos tal como los describe su módulo. RNF-MAN-03 (S2, D9): el catálogo junta
/// lo que publican los manifiestos.
/// </summary>
public sealed class CatalogoDePermisosTests
{
    private static DeclaracionDePermiso D(string nombre) => new(new Permiso(nombre), "Grupo", nombre, "Texto.");

    [Fact]
    public void El_Nucleo_declara_cada_uno_de_sus_permisos_una_sola_vez()
    {
        Assert.Equal(
            Enum.GetNames<PermisoDelNucleo>().Order(),
            DeclaracionesDelNucleo.Todas.Select(d => d.Permiso.Nombre).Order());
    }

    [Fact]
    public void Cada_declaracion_del_Nucleo_tiene_grupo_nombre_y_texto_con_punto_final()
    {
        Assert.All(DeclaracionesDelNucleo.Todas, d =>
        {
            Assert.Contains(d.Grupo, new[]
            {
                DeclaracionesDelNucleo.Empresa, DeclaracionesDelNucleo.UsuariosYSeguridad,
                DeclaracionesDelNucleo.Facturacion,
            });
            Assert.False(string.IsNullOrWhiteSpace(d.Nombre));
            Assert.EndsWith(".", d.Descripcion);
        });
    }

    [Fact]
    public void Los_grupos_del_Nucleo_salen_juntos_y_en_orden()
    {
        Assert.Equal(
            ["Empresa", "Empresa", "Empresa", "Usuarios y seguridad", "Usuarios y seguridad", "Usuarios y seguridad",
                "Usuarios y seguridad", "Facturación", "Facturación", "Facturación", "Facturación"],
            DeclaracionesDelNucleo.Todas.Select(d => d.Grupo));
        Assert.Equal(
            new DeclaracionDePermiso(
                PermisosDelNucleo.Timbrar, "Facturación", "Timbrar facturas", "Sellar las facturas y enviarlas al PAC.",
                PlantillasConPermiso.Administracion),
            DeclaracionesDelNucleo.Todas.Single(d => d.Permiso == PermisosDelNucleo.Timbrar));
        Assert.Equal(
            new DeclaracionDePermiso(
                PermisosDelNucleo.AdministrarModulos, "Empresa", "Administrar módulos",
                "Activar y desactivar los módulos que usa la empresa."),
            DeclaracionesDelNucleo.Todas.Single(d => d.Permiso == PermisosDelNucleo.AdministrarModulos));
    }

    [Fact]
    public void Solo_Administracion_tiene_permisos_del_Nucleo_por_omision_y_nunca_los_de_configurar()
    {
        Assert.Equal(
            [PermisosDelNucleo.VerBitacora, PermisosDelNucleo.AdministrarSeries, PermisosDelNucleo.VerFacturas,
                PermisosDelNucleo.Timbrar, PermisosDelNucleo.Cancelar],
            DeclaracionesDelNucleo.Todas
                .Where(d => d.PorOmision == PlantillasConPermiso.Administracion)
                .Select(d => d.Permiso));
        Assert.DoesNotContain(DeclaracionesDelNucleo.Todas, d => d.PorOmision.HasFlag(PlantillasConPermiso.Ventas));
    }

    [Fact]
    public void Junta_los_permisos_de_los_modulos_en_su_orden()
    {
        var catalogo = CatalogoDePermisos.De(
        [
            new PermisosDeModulo("nucleo", true, [D("A"), D("B")]),
            new PermisosDeModulo("comercial", false, [D("C")]),
            new PermisosDeModulo("facturacion", false, [D("D")]),
        ]);

        Assert.Equal(["A", "B", "C", "D"], catalogo.Todos.Select(d => d.Permiso.Nombre));
        Assert.Equal(["A", "B", "D"], catalogo.Disponibles(new HashSet<string> { "facturacion" }).Select(d => d.Permiso.Nombre));
        Assert.Equal(["A", "B"], catalogo.Disponibles(new HashSet<string>()).Select(d => d.Permiso.Nombre));
    }

    [Fact]
    public void Un_permiso_repetido_no_arma_el_catalogo()
    {
        var error = Assert.Throws<InvalidOperationException>(() => CatalogoDePermisos.De(
        [
            new PermisosDeModulo("nucleo", true, [D("A")]),
            new PermisosDeModulo("comercial", false, [D("A")]),
        ]));

        Assert.Equal("El permiso A está declarado más de una vez.", error.Message);
    }
}
