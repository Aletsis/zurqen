using System.Globalization;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Tests.Dominio;

/// <summary>RF-FAC-06: el total con letra.</summary>
public sealed class ImporteConLetraTests
{
    [Theory]
    [InlineData("0", "CERO PESOS 00/100 M.N.")]
    [InlineData("0.05", "CERO PESOS 05/100 M.N.")]
    [InlineData("1", "UN PESO 00/100 M.N.")]
    [InlineData("16.99", "DIECISÉIS PESOS 99/100 M.N.")]
    [InlineData("21", "VEINTIÚN PESOS 00/100 M.N.")]
    [InlineData("29", "VEINTINUEVE PESOS 00/100 M.N.")]
    [InlineData("30", "TREINTA PESOS 00/100 M.N.")]
    [InlineData("31", "TREINTA Y UN PESOS 00/100 M.N.")]
    [InlineData("99", "NOVENTA Y NUEVE PESOS 00/100 M.N.")]
    [InlineData("100", "CIEN PESOS 00/100 M.N.")]
    [InlineData("101", "CIENTO UN PESOS 00/100 M.N.")]
    [InlineData("500", "QUINIENTOS PESOS 00/100 M.N.")]
    [InlineData("742.10", "SETECIENTOS CUARENTA Y DOS PESOS 10/100 M.N.")]
    [InlineData("1000", "MIL PESOS 00/100 M.N.")]
    [InlineData("1160.00", "MIL CIENTO SESENTA PESOS 00/100 M.N.")]
    [InlineData("1999", "MIL NOVECIENTOS NOVENTA Y NUEVE PESOS 00/100 M.N.")]
    [InlineData("2000", "DOS MIL PESOS 00/100 M.N.")]
    [InlineData("21000", "VEINTIÚN MIL PESOS 00/100 M.N.")]
    [InlineData("100000", "CIEN MIL PESOS 00/100 M.N.")]
    [InlineData("999999.99", "NOVECIENTOS NOVENTA Y NUEVE MIL NOVECIENTOS NOVENTA Y NUEVE PESOS 99/100 M.N.")]
    [InlineData("1000000", "UN MILLÓN DE PESOS 00/100 M.N.")]
    [InlineData("1000001", "UN MILLÓN UN PESOS 00/100 M.N.")]
    [InlineData("2500000", "DOS MILLONES QUINIENTOS MIL PESOS 00/100 M.N.")]
    [InlineData("31000000", "TREINTA Y UN MILLONES DE PESOS 00/100 M.N.")]
    [InlineData("1000000000", "MIL MILLONES DE PESOS 00/100 M.N.")]
    [InlineData("1000000000000", "UN BILLÓN DE PESOS 00/100 M.N.")]
    [InlineData("2000003000000", "DOS BILLONES TRES MILLONES DE PESOS 00/100 M.N.")]
    public void Se_escribe_como_en_una_factura(string importe, string esperado) =>
        Assert.Equal(esperado, ImporteConLetra.EnPesos(decimal.Parse(importe, CultureInfo.InvariantCulture)));

    /// <summary>Cada palabra al menos una vez: un error en una saldría impreso en la factura.</summary>
    [Theory]
    [InlineData(5, "CINCO")]
    [InlineData(6, "SEIS")]
    [InlineData(7, "SIETE")]
    [InlineData(8, "OCHO")]
    [InlineData(10, "DIEZ")]
    [InlineData(11, "ONCE")]
    [InlineData(12, "DOCE")]
    [InlineData(13, "TRECE")]
    [InlineData(14, "CATORCE")]
    [InlineData(15, "QUINCE")]
    [InlineData(17, "DIECISIETE")]
    [InlineData(18, "DIECIOCHO")]
    [InlineData(19, "DIECINUEVE")]
    [InlineData(20, "VEINTE")]
    [InlineData(22, "VEINTIDÓS")]
    [InlineData(23, "VEINTITRÉS")]
    [InlineData(24, "VEINTICUATRO")]
    [InlineData(25, "VEINTICINCO")]
    [InlineData(26, "VEINTISÉIS")]
    [InlineData(27, "VEINTISIETE")]
    [InlineData(28, "VEINTIOCHO")]
    [InlineData(50, "CINCUENTA")]
    [InlineData(70, "SETENTA")]
    [InlineData(80, "OCHENTA")]
    [InlineData(200, "DOSCIENTOS")]
    [InlineData(300, "TRESCIENTOS")]
    [InlineData(400, "CUATROCIENTOS")]
    [InlineData(600, "SEISCIENTOS")]
    [InlineData(800, "OCHOCIENTOS")]
    public void Escribe_bien_cada_numero(int pesos, string letra) =>
        Assert.Equal($"{letra} PESOS 00/100 M.N.", ImporteConLetra.EnPesos(pesos));

    [Theory]
    [InlineData("-0.01")]
    [InlineData("0.001")]
    [InlineData("10000000000000000")]
    public void Lo_que_no_es_un_importe_es_un_error_de_programacion(string importe) =>
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ImporteConLetra.EnPesos(decimal.Parse(importe, CultureInfo.InvariantCulture)));

    [Fact]
    public void Admite_lo_mas_que_cabe_en_la_base() =>
        Assert.EndsWith("PESOS 99/100 M.N.", ImporteConLetra.EnPesos(9_999_999_999_999_999.99m));
}
