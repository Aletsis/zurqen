using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Dominio.Series;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>RF-NUC-09.</summary>
public sealed class SerieTests
{
    private static Serie ConFolios(string prefijo)
    {
        var serie = Crear.Serie(prefijo, TipoDocumento.Factura);
        typeof(Serie).GetProperty(nameof(Serie.SiguienteFolio))!.SetValue(serie, 2L);
        return serie;
    }

    [Fact]
    public void Una_serie_nueva_es_de_su_sucursal_esta_activa_y_empieza_en_el_folio_1()
    {
        var sucursal = Crear.Sucursal();

        var serie = Serie.Crear(sucursal, TipoDocumento.Factura, Crear.Prefijo("A"), hayPredeterminada: true).Valor;

        Assert.Equal(sucursal.Id, serie.SucursalId);
        Assert.Equal(TipoDocumento.Factura, serie.TipoDocumento);
        Assert.Equal(1, serie.SiguienteFolio);
        Assert.True(serie.Activa);
        Assert.False(serie.Predeterminada);
        Assert.False(serie.TieneFolios);
        Assert.False(serie.TieneEmpresa);
        Assert.Equal(7, serie.Id.Version);
    }

    [Fact]
    public void Si_no_hay_predeterminada_lo_es_la_nueva()
    {
        var serie = Serie.Crear(Crear.Sucursal(), TipoDocumento.Pago, Crear.Prefijo("P"), hayPredeterminada: false).Valor;

        Assert.True(serie.Predeterminada);
    }

    [Fact]
    public void Rechaza_un_tipo_de_documento_inexistente()
    {
        var resultado = Serie.Crear(Crear.Sucursal(), (TipoDocumento)99, Crear.Prefijo("A"), false);

        var error = Assert.IsType<ErrorDeValidacion>(resultado.Error);
        Assert.Equal(["El tipo de documento no existe."], error.Errores["tipoDocumento"]);
    }

    [Fact]
    public void No_se_agregan_series_a_una_sucursal_desactivada()
    {
        var sucursal = Crear.Sucursal(nombre: "Norte");
        sucursal.Desactivar(hayOtraActiva: true);

        var resultado = Serie.Crear(sucursal, TipoDocumento.Factura, Crear.Prefijo("A"), false);

        Assert.Equal(
            new ErrorDeRegla("Norte está desactivada; actívala antes de agregarle series."), resultado.Error);
    }

    [Fact]
    public void El_prefijo_cambia_mientras_no_haya_folios()
    {
        var serie = Crear.Serie("A");

        Assert.False(serie.CambiarPrefijo(Crear.Prefijo("a")).Valor);
        Assert.True(serie.CambiarPrefijo(Crear.Prefijo("B")).Valor);

        Assert.Equal("B", serie.Prefijo.Valor);
    }

    [Fact]
    public void Con_folios_tomados_el_prefijo_ya_no_cambia()
    {
        var serie = ConFolios("A");

        Assert.True(serie.TieneFolios);
        Assert.False(serie.CambiarPrefijo(Crear.Prefijo("A")).Valor);
        Assert.Equal(
            new ErrorDeRegla(
                "La serie A ya tiene folios tomados y su prefijo no se puede cambiar; desactívala y crea otra."),
            serie.CambiarPrefijo(Crear.Prefijo("B")).Error);
        Assert.Equal("A", serie.Prefijo.Valor);
    }

    [Theory]
    [InlineData(TipoDocumento.Cotizacion, "cotizaciones")]
    [InlineData(TipoDocumento.Factura, "facturas")]
    [InlineData(TipoDocumento.NotaCredito, "notas de crédito")]
    [InlineData(TipoDocumento.Pago, "pagos")]
    public void La_predeterminada_no_se_desactiva_si_hay_otra_activa(TipoDocumento tipo, string documentos)
    {
        var serie = Crear.Serie("A", tipo, predeterminada: true);

        Assert.Equal(
            new ErrorDeRegla($"A es la serie predeterminada para {documentos}; elige otra antes de desactivarla."),
            serie.Desactivar(hayOtraActiva: true).Error);
        Assert.True(serie.Activa);
        Assert.True(serie.Predeterminada);
    }

    [Fact]
    public void Un_tipo_sin_nombre_es_un_error_de_programacion() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ((TipoDocumento)99).EnPlural());

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Al_desactivarla_deja_de_ser_predeterminada(bool predeterminada, bool hayOtraActiva)
    {
        var serie = Crear.Serie("A", predeterminada: predeterminada);

        Assert.True(serie.Desactivar(hayOtraActiva).EsExito);

        Assert.False(serie.Activa);
        Assert.False(serie.Predeterminada);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Al_activarla_es_predeterminada_solo_si_no_hay_otra(bool hayPredeterminada)
    {
        var serie = Crear.Serie("A");
        serie.Desactivar(hayOtraActiva: true);

        serie.Activar(hayPredeterminada);

        Assert.True(serie.Activa);
        Assert.Equal(!hayPredeterminada, serie.Predeterminada);
    }

    [Fact]
    public void Solo_una_activa_puede_ser_predeterminada()
    {
        var serie = Crear.Serie("A");
        serie.Desactivar(hayOtraActiva: true);

        Assert.Equal(
            new ErrorDeRegla("La serie A está desactivada; actívala antes de hacerla predeterminada."),
            serie.HacerPredeterminada().Error);
        Assert.False(serie.Predeterminada);

        serie.Activar(hayPredeterminada: true);
        Assert.True(serie.HacerPredeterminada().EsExito);
        Assert.True(serie.Predeterminada);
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
