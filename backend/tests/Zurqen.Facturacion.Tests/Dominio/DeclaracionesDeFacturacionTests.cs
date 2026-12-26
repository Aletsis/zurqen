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
    [InlineData("ConfigurarTextosDelPdf", "Configurar textos del PDF")]
    public void Solo_Administracion_los_tiene_por_omision(string permiso, string nombre)
    {
        var declaracion = Assert.Single(DeclaracionesDeFacturacion.Todas, d => d.Permiso.ToString() == permiso);

        Assert.Equal(nombre, declaracion.Nombre);
        Assert.Equal("Facturación", declaracion.Grupo);
        Assert.NotEmpty(declaracion.Descripcion);
        Assert.Equal(PlantillasConPermiso.Administracion, declaracion.PorOmision);
    }

    /// <summary>RF-FAC-10: Dirección tiene todos los permisos; nadie más lo tiene hasta que ella lo dé.</summary>
    [Fact]
    public void Configurar_el_PAC_es_de_entrada_solo_de_Direccion()
    {
        var declaracion = Assert.Single(DeclaracionesDeFacturacion.Todas, d => d.Permiso.ToString() == "ConfigurarPac");

        Assert.Equal(("Configurar PAC", "Facturación"), (declaracion.Nombre, declaracion.Grupo));
        Assert.Equal("Elegir con qué PAC se timbra y guardar sus credenciales.", declaracion.Descripcion);
        Assert.Equal(PlantillasConPermiso.Ninguna, declaracion.PorOmision);
    }
}
