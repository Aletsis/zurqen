using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Fiscal.Aplicacion.Catalogos;
using Zurqen.Fiscal.Dominio.Catalogos;
using Zurqen.Fiscal.Tests.Soporte;
using static Zurqen.Fiscal.Tests.Soporte.BaseDePruebas;

namespace Zurqen.Fiscal.Tests.Aplicacion;

/// <summary>RF-FIS-01: lo que muestra un selector con búsqueda.</summary>
public sealed class SugerirClavesSatManejadorTests
{
    // 03:00 UTC del 1 de enero es todavía 31 de diciembre en el centro de México (UTC-6).
    private static readonly RelojFijo Reloj = new(new DateTimeOffset(2027, 1, 1, 3, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Pide_hasta_veinte_vigentes_hoy_con_el_texto_normalizado_y_conserva_su_orden()
    {
        var consulta = new ConsultaEnMemoria(
            ClaveDeCatalogo.Crear(CatalogoSat.ClaveUnidad, Leida("MTR", "Metro"), DateTimeOffset.UnixEpoch),
            ClaveDeCatalogo.Crear(CatalogoSat.ClaveUnidad, Leida("MTK", "Metro cuadrado"), DateTimeOffset.UnixEpoch));

        var claves = await new SugerirClavesSatManejador(consulta, Reloj).ManejarAsync(
            new SugerirClavesSat(CatalogoSat.ClaveUnidad, "  MÉTRO "), default);

        Assert.Equal(["MTR", "MTK"], claves.Valor.Select(c => c.Clave));
        Assert.Equal((CatalogoSat.ClaveUnidad, "metro", new DateOnly(2026, 12, 31), 20), consulta.Sugerida);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("  ", false)]
    [InlineData("101", false)]
    [InlineData("100", true)]
    public async Task Exige_algo_que_buscar_de_hasta_cien_caracteres(string? buscar, bool valida)
    {
        var consulta = new ConsultaEnMemoria();
        var texto = int.TryParse(buscar, out var largo) ? new string('a', largo) : buscar;

        var resultado = await new SugerirClavesSatManejador(consulta, Reloj).ManejarAsync(
            new SugerirClavesSat(CatalogoSat.ClaveUnidad, texto), default);

        Assert.Equal(valida, resultado.EsExito);
        Assert.Equal(valida, consulta.Sugerida is not null);
        Assert.Equal(
            valida ? null : "Escribe qué buscar, con hasta 100 caracteres.",
            (resultado.Error as ErrorDeValidacion)?.Errores["buscar"].Single());
    }
}
