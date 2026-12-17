using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Fiscal.Dominio.Catalogos;
using static Zurqen.Fiscal.Tests.Soporte.BaseDePruebas;

namespace Zurqen.Fiscal.Tests.Dominio;

public sealed class ClaveDeCatalogoTests
{
    private static readonly DateTimeOffset Antes = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Ahora = new(2026, 12, 17, 0, 0, 0, TimeSpan.Zero);

    private static readonly ClaveLeida Original = Leida("601", "General de Ley", atributos: new Dictionary<string, string>
    {
        ["fisica"] = "false",
        ["moral"] = "true",
    });

    [Fact]
    public void Se_crea_con_lo_leido()
    {
        var clave = ClaveDeCatalogo.Crear(CatalogoSat.RegimenFiscal, Original, Ahora);

        Assert.Equal(
            (CatalogoSat.RegimenFiscal, "601", "601", "General de Ley", "601 general de ley", new DateOnly(2022, 1, 1),
                (DateOnly?)null, Ahora),
            (clave.Catalogo, clave.Identidad, clave.Clave, clave.Descripcion, clave.Busqueda, clave.VigenteDesde,
                clave.VigenteHasta, clave.ActualizadaEn));
        Assert.Equal(Original.Atributos, clave.Atributos);
    }

    [Fact]
    public void Lo_mismo_otra_vez_no_cambia_nada()
    {
        var clave = ClaveDeCatalogo.Crear(CatalogoSat.RegimenFiscal, Original, Antes);

        Assert.False(clave.Actualizar(Original with { Atributos = new Dictionary<string, string>(Original.Atributos) }, Ahora));
        Assert.Equal(Antes, clave.ActualizadaEn);
    }

    public static TheoryData<string> Cambios => ["clave", "descripcion", "busqueda", "desde", "hasta", "atributo", "atributos"];

    [Theory]
    [MemberData(nameof(Cambios))]
    public void Cualquier_cambio_del_SAT_se_toma(string cambio)
    {
        var clave = ClaveDeCatalogo.Crear(CatalogoSat.RegimenFiscal, Original, Antes);
        var nueva = cambio switch
        {
            "clave" => Original with { Clave = "602" },
            "descripcion" => Original with { Descripcion = "Otra" },
            "busqueda" => Original with { Busqueda = "otra" },
            "desde" => Original with { VigenteDesde = new DateOnly(2023, 1, 1) },
            "hasta" => Original with { VigenteHasta = new DateOnly(2030, 1, 1) },
            "atributo" => Original with { Atributos = new Dictionary<string, string> { ["fisica"] = "true", ["moral"] = "true" } },
            _ => Original with { Atributos = new Dictionary<string, string> { ["fisica"] = "false" } },
        };

        Assert.True(clave.Actualizar(nueva, Ahora));
        Assert.Equal(
            (nueva.Clave, nueva.Descripcion, nueva.Busqueda, nueva.VigenteDesde, nueva.VigenteHasta, Ahora),
            (clave.Clave, clave.Descripcion, clave.Busqueda, clave.VigenteDesde, clave.VigenteHasta, clave.ActualizadaEn));
        Assert.Equal(nueva.Atributos, clave.Atributos);
    }

    [Fact]
    public void Se_entrega_como_clave_del_SAT()
    {
        var clave = ClaveDeCatalogo.Crear(CatalogoSat.RegimenFiscal, Original with { VigenteHasta = new DateOnly(2030, 1, 1) }, Ahora);

        var sat = clave.AClaveSat();

        Assert.Equal(("601", "General de Ley", new DateOnly(2022, 1, 1), (DateOnly?)new DateOnly(2030, 1, 1)),
            (sat.Clave, sat.Descripcion, sat.VigenteDesde, sat.VigenteHasta));
        Assert.Equal(Original.Atributos, sat.Atributos);
    }

    [Theory]
    [InlineData("2021-12-31", false)]
    [InlineData("2022-01-01", true)]
    [InlineData("2030-01-01", true)]
    [InlineData("2030-01-02", false)]
    public void Esta_vigente_entre_sus_fechas_incluidas(string fecha, bool vigente)
    {
        var sat = new ClaveSat("601", "General", new DateOnly(2022, 1, 1), new DateOnly(2030, 1, 1),
            new Dictionary<string, string>());

        Assert.Equal(vigente, sat.EstaVigenteEl(DateOnly.Parse(fecha)));
        Assert.True((sat with { VigenteHasta = null }).EstaVigenteEl(new DateOnly(2099, 1, 1)));
    }
}
