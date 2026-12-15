using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Series;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Dominio;

public sealed class SerieTests
{
    [Fact]
    public void Una_serie_nueva_empieza_en_el_folio_1_y_sin_empresa()
    {
        var serie = Crear.Serie("A", TipoDocumento.Factura);

        Assert.Equal(1, serie.SiguienteFolio);
        Assert.Equal(TipoDocumento.Factura, serie.TipoDocumento);
        Assert.False(serie.TieneEmpresa);
        Assert.Equal(7, serie.Id.Version);
    }

    [Fact]
    public void Rechaza_un_tipo_de_documento_inexistente()
    {
        var resultado = Serie.Crear((TipoDocumento)99, Crear.Prefijo("A"));

        var error = Assert.IsType<ErrorDeValidacion>(resultado.Error);
        Assert.Equal(["El tipo de documento no existe."], error.Errores["tipoDocumento"]);
    }

    [Fact]
    public void Sin_prefijo_es_un_error_de_programacion()
    {
        Assert.Throws<ArgumentNullException>(() => Serie.Crear(TipoDocumento.Factura, null!));
    }

    [Fact]
    public void La_empresa_se_asigna_una_sola_vez()
    {
        var serie = Crear.Serie("A");
        var empresa = Guid.CreateVersion7();

        serie.AsignarEmpresa(empresa);
        serie.AsignarEmpresa(empresa);

        Assert.Equal(empresa, serie.EmpresaId);
        Assert.Throws<InvalidOperationException>(() => serie.AsignarEmpresa(Guid.CreateVersion7()));
        Assert.Throws<ArgumentException>(() => Crear.Serie("B").AsignarEmpresa(Guid.Empty));
    }
}
