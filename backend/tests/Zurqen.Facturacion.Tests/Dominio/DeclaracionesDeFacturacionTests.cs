using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Permisos;

namespace Zurqen.Facturacion.Tests.Dominio;

/// <summary>Permisos que publica Facturación (RF-NUC-03; S2, D9).</summary>
public class DeclaracionesDeFacturacionTests
{
    /// <summary>Los nombres son los que tenían en el Núcleo: así están guardados los ajustes de las empresas.</summary>
    [Theory]
    [InlineData("VerFacturas", "Ver facturas")]
    [InlineData("Timbrar", "Timbrar facturas")]
    [InlineData("Cancelar", "Cancelar facturas")]
    public void Solo_Administracion_los_tiene_por_omision(string permiso, string nombre)
    {
        var declaracion = Assert.Single(DeclaracionesDeFacturacion.Todas, d => d.Permiso.ToString() == permiso);

        Assert.Equal(nombre, declaracion.Nombre);
        Assert.Equal("Facturación", declaracion.Grupo);
        Assert.NotEmpty(declaracion.Descripcion);
        Assert.Equal(PlantillasConPermiso.Administracion, declaracion.PorOmision);
    }
}
