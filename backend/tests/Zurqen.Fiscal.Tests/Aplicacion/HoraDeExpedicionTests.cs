using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Fiscal.Aplicacion.Cfdi;
using Zurqen.Fiscal.Dominio.Catalogos;
using Zurqen.Fiscal.Tests.Soporte;

namespace Zurqen.Fiscal.Tests.Aplicacion;

/// <summary>RF-FAC-02: la fecha del CFDI es la hora del lugar de expedición.</summary>
public sealed class HoraDeExpedicionTests
{
    private readonly ConsultaEnMemoria _consulta = new(ClaveDeCatalogo.Crear(
        CatalogoSat.CodigoPostal,
        BaseDePruebas.Leida("77500", "Cancún", atributos: new Dictionary<string, string>
        {
            ["veranoDiferencia"] = "-5",
            ["inviernoDiferencia"] = "-5",
        }),
        DateTimeOffset.UnixEpoch));

    // En el centro todavía es 31 de diciembre; en Cancún ya es 1 de enero.
    private Task<DateTime?> Ahora(string codigoPostal) =>
        new HoraDeExpedicion(_consulta, new RelojFijo(new DateTimeOffset(2027, 1, 1, 5, 30, 0, TimeSpan.Zero)))
            .AhoraAsync(codigoPostal, default);

    [Fact]
    public async Task Es_la_del_codigo_postal_y_no_la_del_centro()
    {
        Assert.Equal(new DateTime(2027, 1, 1, 0, 30, 0), await Ahora("77500"));
        Assert.Equal((CatalogoSat.CodigoPostal, "77500", new DateOnly(2026, 12, 31)), _consulta.Obtenida);
    }

    [Fact]
    public async Task Sin_el_codigo_postal_en_el_catalogo_no_hay_hora() => Assert.Null(await Ahora("00000"));
}
