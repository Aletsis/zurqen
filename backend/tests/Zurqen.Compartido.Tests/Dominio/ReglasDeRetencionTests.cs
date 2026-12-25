using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Compartido.Tests.Dominio;

/// <summary>RF-FIS-03: qué se retiene según quién factura, a quién y qué.</summary>
public sealed class ReglasDeRetencionTests
{
    private const string Fisica = "XYZW850630AB1";
    private const string Moral = "ABC010101AB1";

    private static Rfc? Leer(string? rfc) => rfc is null ? null : Rfc.Crear(rfc).Valor;

    [Theory]
    [InlineData(Fisica, "626", false, Moral, true)]
    [InlineData(Fisica, "626", true, Moral, false)]
    [InlineData(Fisica, "612", false, Moral, false)]
    [InlineData(Moral, "626", false, Moral, false)]
    [InlineData(Fisica, "626", false, Fisica, false)]
    [InlineData(Fisica, "626", false, Rfc.PublicoEnGeneral, false)]
    [InlineData(Fisica, "626", false, null, false)]
    public void El_ISR_se_retiene_a_una_persona_fisica_en_RESICO_que_le_factura_a_una_moral(
        string emisor, string regimen, bool sinRetencion, string? receptor, bool lleva) =>
        Assert.Equal(lleva, ReglasDeRetencion.LlevaIsr(Leer(emisor)!, regimen, sinRetencion, Leer(receptor)));

    [Theory]
    [InlineData(RetencionDeIva.DosTercerasPartes, Fisica, Moral, "0.16", "0.106667")]
    [InlineData(RetencionDeIva.DosTercerasPartes, Fisica, Moral, "0.08", "0.053333")]
    [InlineData(RetencionDeIva.DosTercerasPartes, Moral, Moral, "0.16", null)]
    [InlineData(RetencionDeIva.DosTercerasPartes, Fisica, Fisica, "0.16", null)]
    [InlineData(RetencionDeIva.DosTercerasPartes, Fisica, null, "0.16", null)]
    [InlineData(RetencionDeIva.DosTercerasPartes, Fisica, Moral, "0", null)]
    [InlineData(RetencionDeIva.DosTercerasPartes, Fisica, Moral, null, null)]
    [InlineData(RetencionDeIva.Autotransporte, Fisica, Moral, "0.16", "0.04")]
    [InlineData(RetencionDeIva.Autotransporte, Moral, Moral, "0.16", "0.04")]
    [InlineData(RetencionDeIva.Autotransporte, Moral, Fisica, "0.16", null)]
    [InlineData(RetencionDeIva.Autotransporte, Moral, Moral, "0", null)]
    [InlineData(RetencionDeIva.Ninguna, Fisica, Moral, "0.16", null)]
    public void El_IVA_se_retiene_segun_lo_que_se_vende(
        RetencionDeIva retencion, string emisor, string? receptor, string? trasladada, string? esperada)
    {
        static decimal? Tasa(string? t) =>
            t is null ? null : decimal.Parse(t, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(
            Tasa(esperada), ReglasDeRetencion.TasaDeIva(retencion, Leer(emisor)!, Leer(receptor), Tasa(trasladada)));
    }
}
