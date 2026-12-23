using Zurqen.Fiscal.Dominio.Catalogos;

namespace Zurqen.Fiscal.Tests.Dominio;

/// <summary>RF-FAC-02: la hora local de un código postal, con los husos como los escribe el SAT.</summary>
public sealed class HusoHorarioTests
{
    /// <summary>Tijuana (Tiempo del Noroeste).</summary>
    private static readonly Dictionary<string, string> Noroeste = new()
    {
        ["veranoMes"] = "Marzo",
        ["veranoDia"] = "Segundo domingo",
        ["veranoHora"] = "02:00",
        ["veranoDiferencia"] = "-7",
        ["inviernoMes"] = "Noviembre",
        ["inviernoDia"] = "Primer domingo",
        ["inviernoHora"] = "02:00",
        ["inviernoDiferencia"] = "-8",
    };

    private static Dictionary<string, string> Fijo(string horas) =>
        new() { ["veranoDiferencia"] = horas, ["inviernoDiferencia"] = horas };

    private static string Local(Dictionary<string, string> atributos, string utc) =>
        HusoHorario.De(atributos).HoraLocal(DateTimeOffset.Parse(utc)).ToString("yyyy-MM-dd HH:mm:ss.fff");

    [Theory]
    [InlineData("-6", "2026-12-31 23:59:59.000")] // Centro
    [InlineData("-5", "2027-01-01 00:59:59.000")] // Cancún
    [InlineData("-7", "2026-12-31 22:59:59.000")] // Hermosillo
    public void Sin_horario_de_verano_la_diferencia_es_fija_y_se_quitan_las_fracciones(string horas, string local) =>
        Assert.Equal(local, Local(Fijo(horas), "2027-01-01T05:59:59.987Z"));

    [Theory]
    [InlineData("2027-01-15T12:00:00Z", "2027-01-15 04:00:00.000")]
    [InlineData("2027-03-14T09:59:59Z", "2027-03-14 01:59:59.000")]
    [InlineData("2027-03-14T10:00:00Z", "2027-03-14 03:00:00.000")]
    [InlineData("2027-07-01T12:00:00Z", "2027-07-01 05:00:00.000")]
    [InlineData("2027-11-07T08:59:59Z", "2027-11-07 01:59:59.000")]
    [InlineData("2027-11-07T09:00:00Z", "2027-11-07 01:00:00.000")]
    [InlineData("2028-01-01T07:30:00Z", "2027-12-31 23:30:00.000")]
    // Noviembre de 2026 empieza en domingo.
    [InlineData("2026-11-01T08:59:59Z", "2026-11-01 01:59:59.000")]
    [InlineData("2026-11-01T09:00:00Z", "2026-11-01 01:00:00.000")]
    public void En_la_frontera_cambia_el_domingo_que_dice_el_catalogo(string utc, string local) =>
        Assert.Equal(local, Local(Noroeste, utc));

    [Theory]
    [InlineData("2027-01-15T12:00:00Z", "2027-01-15 05:00:00.000")]
    [InlineData("2027-07-01T12:00:00Z", "2027-07-01 06:00:00.000")]
    public void En_Ciudad_Juarez_el_catalogo_trae_las_diferencias_al_reves(string utc, string local) =>
        Assert.Equal(
            local,
            Local(new(Noroeste) { ["veranoDiferencia"] = "-7", ["inviernoDiferencia"] = "-6" }, utc));

    [Theory]
    [InlineData("Tercer domingo", "2027-03-21T10:00:00Z")]
    [InlineData("Cuarto domingo", "2027-03-28T10:00:00Z")]
    [InlineData("PRIMER DOMINGO", "2027-03-07T10:00:00Z")]
    public void Entiende_los_demas_domingos(string dia, string cambio)
    {
        var atributos = new Dictionary<string, string>(Noroeste) { ["veranoDia"] = dia };
        var instante = DateTimeOffset.Parse(cambio);

        Assert.Equal(1, HusoHorario.De(atributos).HoraLocal(instante.AddSeconds(-1)).Hour);
        Assert.Equal(3, HusoHorario.De(atributos).HoraLocal(instante).Hour);
    }

    [Theory]
    [InlineData("Enero", 1)]
    [InlineData("Febrero", 2)]
    [InlineData("Marzo", 3)]
    [InlineData("Abril", 4)]
    [InlineData("Mayo", 5)]
    [InlineData("Junio", 6)]
    [InlineData("Julio", 7)]
    [InlineData("Agosto", 8)]
    [InlineData("Septiembre", 9)]
    [InlineData("Octubre", 10)]
    [InlineData("Noviembre", 11)]
    public void Entiende_los_meses_en_espanol(string mes, int numero)
    {
        var huso = HusoHorario.De(new Dictionary<string, string>(Noroeste)
        {
            ["veranoMes"] = mes,
            ["inviernoMes"] = "Diciembre",
            ["inviernoDia"] = "Cuarto domingo",
        });

        Assert.Equal(4, huso.HoraLocal(new DateTimeOffset(2027, numero, 1, 12, 0, 0, TimeSpan.Zero)).Hour);
        Assert.Equal(5, huso.HoraLocal(new DateTimeOffset(2027, numero, 20, 12, 0, 0, TimeSpan.Zero)).Hour);
        Assert.Equal(4, huso.HoraLocal(new DateTimeOffset(2027, 12, 31, 12, 0, 0, TimeSpan.Zero)).Hour);
    }

    [Theory]
    [InlineData("inviernoDiferencia", "seis")]
    [InlineData("veranoDiferencia", null)]
    [InlineData("veranoMes", "March")]
    [InlineData("inviernoDia", "Último domingo")]
    [InlineData("veranoDia", null)]
    [InlineData("inviernoHora", "a las dos")]
    [InlineData("veranoHora", null)]
    public void Lo_que_no_se_entiende_no_se_adivina(string nombre, string? valor)
    {
        var atributos = new Dictionary<string, string>(Noroeste);
        atributos.Remove(nombre);
        if (valor is not null)
        {
            atributos[nombre] = valor;
        }

        var error = Assert.Throws<FormatException>(() => HusoHorario.De(atributos));

        Assert.Equal($"No se entiende {nombre} en c_CodigoPostal: «{valor}».", error.Message);
    }
}
