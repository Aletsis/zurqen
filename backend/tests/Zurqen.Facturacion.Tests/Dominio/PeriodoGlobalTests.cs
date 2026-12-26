using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Facturas;

namespace Zurqen.Facturacion.Tests.Dominio;

/// <summary>RF-FAC-14: el periodo de la factura global, como lo pide el SAT.</summary>
public sealed class PeriodoGlobalTests
{
    [Theory]
    [InlineData(Periodicidad.Diaria, "01")]
    [InlineData(Periodicidad.Semanal, "02")]
    [InlineData(Periodicidad.Quincenal, "03")]
    [InlineData(Periodicidad.Mensual, "04")]
    public void Usa_las_claves_del_SAT(Periodicidad periodicidad, string clave)
    {
        var periodo = PeriodoGlobal.Crear(periodicidad, 3, 2026).Valor;

        Assert.Equal((clave, "03", 2026), (periodo.ClaveDePeriodicidad, periodo.ClaveDeMes, periodo.Anio));
    }

    [Theory]
    [InlineData(1, 2022)]
    [InlineData(12, 9999)]
    public void Admite_los_extremos(int mes, int anio) => Assert.True(PeriodoGlobal.Crear(Periodicidad.Diaria, mes, anio).EsExito);

    [Theory]
    [InlineData(null, null, null)]
    [InlineData((Periodicidad)5, 0, 2021)]
    [InlineData((Periodicidad)0, 13, 10000)]
    public void Dice_que_falta(Periodicidad? periodicidad, int? mes, int? anio)
    {
        var errores = Assert.IsType<ErrorDeValidacion>(PeriodoGlobal.Crear(periodicidad, mes, anio).Error).Errores;

        Assert.Equal(
            [
                ("anio", "Escribe el año de las ventas, con cuatro dígitos."),
                ("mes", "Elige el mes de las ventas."),
                ("periodicidad", "Elige si las ventas son de un día, una semana, una quincena o un mes."),
            ],
            errores.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => (e.Key, Assert.Single(e.Value))));
    }

    [Theory]
    [InlineData(1, 2027, null)]
    [InlineData(1, 2026, null)]
    [InlineData(2, 2027, "El periodo de la factura global todavía no empieza. Corrige el mes o el año.")]
    [InlineData(1, 2028, "El periodo de la factura global todavía no empieza. Corrige el mes o el año.")]
    [InlineData(12, 2025, "El SAT solo admite ventas de este año o del anterior en una factura global. Corrige el año.")]
    public void Se_compara_con_la_fecha_del_CFDI(int mes, int anio, string? motivo) =>
        Assert.Equal(motivo, PeriodoGlobal.Crear(Periodicidad.Mensual, mes, anio).Valor.Revisar(new DateOnly(2027, 1, 5)));
}
