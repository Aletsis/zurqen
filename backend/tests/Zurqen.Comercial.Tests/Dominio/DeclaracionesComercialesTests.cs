using Zurqen.Comercial.Dominio.Permisos;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Tests.Dominio;

/// <summary>Permisos que publica Comercial (RF-NUC-03; S2, D9).</summary>
public class DeclaracionesComercialesTests
{
    [Theory]
    [InlineData("VerClientes", "Ver clientes")]
    [InlineData("AdministrarClientes", "Administrar clientes")]
    [InlineData("VerProductos", "Ver productos y servicios")]
    [InlineData("AdministrarProductos", "Administrar productos y servicios")]
    [InlineData("CambiarPrecios", "Cambiar precios")]
    public void Ventas_y_Administracion_tienen_los_permisos_de_Comercial_por_omision(string permiso, string nombre)
    {
        var declaracion = Assert.Single(DeclaracionesComerciales.Todas, d => d.Permiso.ToString() == permiso);

        Assert.Equal(nombre, declaracion.Nombre);
        Assert.Equal("Comercial", declaracion.Grupo);
        Assert.NotEmpty(declaracion.Descripcion);
        Assert.Equal(PlantillasConPermiso.Ventas | PlantillasConPermiso.Administracion, declaracion.PorOmision);
    }
}
