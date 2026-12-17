using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Permisos;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>RF-NUC-03: la pantalla dibuja los permisos tal como los describe el catálogo.</summary>
public sealed class CatalogoDePermisosTests
{
    [Fact]
    public void Cada_permiso_tiene_una_sola_descripcion()
    {
        Assert.Equal(
            Enum.GetValues<Permiso>().Order(),
            CatalogoDePermisos.Todos.Select(d => d.Permiso).Order());
        Assert.Equal(CatalogoDePermisos.Todos.Count, CatalogoDePermisos.Todos.Select(d => d.Permiso).Distinct().Count());
    }

    [Fact]
    public void Cada_descripcion_tiene_grupo_nombre_y_texto_con_punto_final()
    {
        Assert.All(CatalogoDePermisos.Todos, d =>
        {
            Assert.Contains(d.Grupo, new[]
            {
                CatalogoDePermisos.Empresa, CatalogoDePermisos.UsuariosYSeguridad, CatalogoDePermisos.Facturacion,
            });
            Assert.False(string.IsNullOrWhiteSpace(d.Nombre));
            Assert.EndsWith(".", d.Descripcion);
        });
    }

    [Fact]
    public void Los_grupos_salen_juntos_y_en_orden()
    {
        Assert.Equal(
            ["Empresa", "Empresa", "Usuarios y seguridad", "Usuarios y seguridad", "Usuarios y seguridad",
                "Usuarios y seguridad", "Facturación", "Facturación", "Facturación", "Facturación"],
            CatalogoDePermisos.Todos.Select(d => d.Grupo));
        Assert.Equal(
            new DescripcionDePermiso(
                Permiso.Timbrar, "Facturación", "Timbrar facturas", "Sellar las facturas y enviarlas al PAC."),
            CatalogoDePermisos.Todos.Single(d => d.Permiso == Permiso.Timbrar));
    }
}
