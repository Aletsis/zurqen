using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Contratos.Impuestos;
using Zurqen.Fiscal.Dominio.Impuestos;

namespace Zurqen.Fiscal.Tests.Dominio;

/// <summary>RF-FIS-02, RF-FIS-03 y RNF-EXA-01: importes, impuestos y totales al centavo.</summary>
public sealed class CalculadoraDeImpuestosTests
{
    private static ImpuestoPorCalcular Iva(decimal tasa) => new("002", "Tasa", tasa);

    private static ImpuestoPorCalcular Isr(decimal tasa) => new("001", "Tasa", tasa);

    private static ImpuestoPorCalcular IvaExento => new("002", "Exento", null);

    private static PartidaPorCalcular Partida(
        decimal cantidad = 1m,
        decimal valorUnitario = 100m,
        string objetoImp = "02",
        ImpuestoPorCalcular[]? traslados = null,
        params ImpuestoPorCalcular[] retenciones) =>
        new(cantidad, valorUnitario, objetoImp, traslados ?? [Iva(0.16m)], retenciones);

    private static Resultado<DocumentoCalculado> Calcular(params PartidaPorCalcular[] partidas) =>
        new CalculadoraDeImpuestos().Calcular(partidas);

    private static (string Campo, string Mensaje) ErrorUnico(params PartidaPorCalcular[] partidas)
    {
        var (campo, mensajes) = Assert.Single(Assert.IsType<ErrorDeValidacion>(Calcular(partidas).Error).Errores);
        return (campo, Assert.Single(mensajes));
    }

    [Fact]
    public void Una_partida_con_iva_de_16()
    {
        var documento = Calcular(Partida(3m, 149.99m)).Valor;

        var partida = Assert.Single(documento.Partidas);
        Assert.Equal(449.97m, partida.Importe);
        Assert.Equal([new ImpuestoCalculado("002", "Tasa", 0.16m, 449.97m, 72.00m)], partida.Traslados);
        Assert.Empty(partida.Retenciones);
        Assert.Equal(partida.Traslados, documento.Traslados);
        Assert.Empty(documento.Retenciones);
        Assert.Equal(
            (449.97m, 72.00m, 0m, 521.97m),
            (documento.Subtotal, documento.TotalTrasladado, documento.TotalRetenido, documento.Total));
    }

    [Theory]
    [InlineData("0.16", "16.00")]
    [InlineData("0.08", "8.00")]
    [InlineData("0", "0.00")]
    public void Cada_tasa_de_iva(string tasa, string importe)
    {
        var traslado = Assert.Single(Calcular(Partida(traslados: [Iva(Dec(tasa))])).Valor.Traslados);

        Assert.Equal((Dec(tasa), 100m, Dec(importe)), (traslado.Tasa, traslado.Base, traslado.Importe));
    }

    [Fact]
    public void Lo_exento_lleva_base_pero_no_tasa_ni_importe()
    {
        var documento = Calcular(Partida(traslados: [IvaExento]), Partida(2m, traslados: [IvaExento])).Valor;

        Assert.Equal([new ImpuestoCalculado("002", "Exento", null, 100m, null)], documento.Partidas[0].Traslados);
        Assert.Equal([new ImpuestoCalculado("002", "Exento", null, 300m, null)], documento.Traslados);
        Assert.Equal((0m, 300m), (documento.TotalTrasladado, documento.Total));
    }

    [Theory]
    [InlineData("01")]
    [InlineData("03")]
    [InlineData("04")]
    public void Sin_desglose_solo_suma_el_importe(string objetoImp)
    {
        var documento = Calcular(Partida(objetoImp: objetoImp, traslados: []), Partida()).Valor;

        Assert.Empty(documento.Partidas[0].Traslados);
        Assert.Equal(100m, Assert.Single(documento.Traslados).Base);
        Assert.Equal((200m, 216m), (documento.Subtotal, documento.Total));
    }

    [Fact]
    public void El_resumen_junta_por_tasa_en_el_orden_en_que_aparecen()
    {
        var documento = Calcular(
            Partida(1m, 50m),
            Partida(1m, 20m, traslados: [Iva(0m)]),
            Partida(1m, 30m, traslados: [IvaExento]),
            Partida(2m, 25m)).Valor;

        Assert.Equal(
            [
                new ImpuestoCalculado("002", "Tasa", 0.16m, 100m, 16m),
                new ImpuestoCalculado("002", "Tasa", 0m, 20m, 0m),
                new ImpuestoCalculado("002", "Exento", null, 30m, null),
            ],
            documento.Traslados);
        Assert.Equal((150m, 166m), (documento.Subtotal, documento.Total));
    }

    [Fact]
    public void La_misma_tasa_escrita_con_mas_ceros_es_la_misma() =>
        Assert.Equal(200m, Assert.Single(
            Calcular(Partida(traslados: [Iva(0.16m)]), Partida(traslados: [Iva(0.160000m)])).Valor.Traslados).Base);

    /// <summary>RF-FIS-03: el motor aplica las que se le piden; ninguna está activa hasta que las confirme el despacho.</summary>
    [Fact]
    public void Las_retenciones_se_resumen_por_impuesto_y_se_restan()
    {
        var documento = Calcular(
            Partida(1m, 1000m, retenciones: [Isr(0.0125m), Iva(0.106667m)]),
            Partida(1m, 500m, retenciones: [Isr(0.1m)])).Valor;

        Assert.Equal(
            [new("001", "Tasa", 0.0125m, 1000m, 12.50m), new("002", "Tasa", 0.106667m, 1000m, 106.67m)],
            documento.Partidas[0].Retenciones);
        Assert.Equal([new("001", 62.50m), new("002", 106.67m)], documento.Retenciones);
        Assert.Equal(
            (1500m, 240m, 169.17m, 1570.83m),
            (documento.Subtotal, documento.TotalTrasladado, documento.TotalRetenido, documento.Total));
    }

    [Theory]
    // La mitad de un centavo sube; al número par más cercano daría 0.12 y 1.02.
    [InlineData("0.125", "1", "0.13")]
    [InlineData("1.025", "1", "1.03")]
    [InlineData("33.333333", "3", "100.00")]
    [InlineData("0.333333", "0.5", "0.17")]
    [InlineData("0.004999", "2", "0.01")]
    [InlineData("999999999.999999", "1000000", "999999999999999.00")]
    public void El_importe_se_redondea_a_centavos(string valorUnitario, string cantidad, string importe) =>
        Assert.Equal(
            Dec(importe),
            Assert.Single(Calcular(Partida(Dec(cantidad), Dec(valorUnitario))).Valor.Partidas).Importe);

    [Fact]
    public void Los_impuestos_se_redondean_por_partida_y_los_totales_suman_lo_redondeado()
    {
        // 0.16 × 0.10 = 0.016 → 0.02 en cada una: 0.06, y no 0.05 como daría calcularlo sobre la suma.
        var documento = Calcular(Partida(1m, 0.10m), Partida(1m, 0.10m), Partida(1m, 0.10m)).Valor;

        Assert.Equal((0.30m, 0.06m, 0.36m), (documento.Subtotal, documento.TotalTrasladado, documento.Total));
    }

    /// <summary>
    /// La matriz del SAT acepta un importe entre estos límites (CFDI40167, CFDI40180 y el de retenciones) y pide que cada
    /// resumen sea el redondeo de la suma de las partidas.
    /// </summary>
    [Fact]
    public void Cumple_los_limites_del_SAT_con_cualquier_cantidad_y_precio()
    {
        var azar = new Random(20261222);
        for (var caso = 0; caso < 3000; caso++)
        {
            var partidas = Enumerable.Range(0, azar.Next(1, 6))
                .Select(_ => Partida(
                    Numero(azar, 500), Numero(azar, 20_000) + 0.01m, "02",
                    [Iva(azar.Next(3) switch { 0 => 0.16m, 1 => 0.08m, _ => 0m })],
                    Isr(0.0125m), Iva(0.106667m)))
                .ToArray();
            var resultado = Calcular(partidas);
            if (!resultado.EsExito)
            {
                // Lo único que puede fallar aquí es una partida de menos de un centavo.
                Assert.Contains(partidas, p => p.Cantidad * p.ValorUnitario < 0.005m);
                continue;
            }

            var documento = resultado.Valor;
            foreach (var (pedida, calculada) in partidas.Zip(documento.Partidas))
            {
                AssertEntreLimites(pedida.Cantidad, pedida.ValorUnitario, pedida.ValorUnitario.Scale, calculada.Importe);
                foreach (var impuesto in calculada.Traslados.Concat(calculada.Retenciones))
                {
                    AssertEntreLimites(impuesto.Base, impuesto.Tasa!.Value, null, impuesto.Importe!.Value);
                }
            }

            Assert.All(documento.Traslados, r => Assert.Equal(
                documento.Partidas.SelectMany(p => p.Traslados).Where(t => t.Tasa == r.Tasa).Sum(t => t.Importe), r.Importe));
            Assert.Equal(documento.Subtotal + documento.TotalTrasladado - documento.TotalRetenido, documento.Total);
        }
    }

    [Fact]
    public void Sin_partidas_no_hay_documento() =>
        Assert.Equal(("partidas", "Agrega al menos una partida."), ErrorUnico());

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.0000001")]
    [InlineData("1000000000000")]
    public void La_cantidad_y_el_precio_son_mayores_que_cero_y_caben_en_la_base(string valor)
    {
        const string regla = "debe ser mayor que cero, con hasta 12 enteros y 6 decimales.";

        Assert.Equal(("partidas.0.cantidad", $"La cantidad {regla}"), ErrorUnico(Partida(cantidad: Dec(valor))));
        Assert.Equal(("partidas.1.valorUnitario", $"El precio {regla}"), ErrorUnico(Partida(), Partida(valorUnitario: Dec(valor))));
    }

    [Fact]
    public void Una_partida_de_menos_de_un_centavo_no_se_admite() =>
        Assert.Equal(
            ("partidas.0.cantidad", "El importe de la partida es menor a un centavo."),
            ErrorUnico(Partida(0.004m, 1m)));

    [Fact]
    public void Los_errores_de_todas_las_partidas_salen_juntos()
    {
        var error = Assert.IsType<ErrorDeValidacion>(Calcular(Partida(0m, 0m), Partida(), Partida(objetoImp: "05")).Error);

        Assert.Equal(["partidas.0.cantidad", "partidas.0.valorUnitario", "partidas.2.objetoImp"], error.Errores.Keys);
    }

    [Fact]
    public void Los_impuestos_van_de_acuerdo_con_el_objeto()
    {
        Assert.Equal(
            ("partidas.0.objetoImp", "Una partida con objeto de impuesto 02 lleva al menos un impuesto trasladado."),
            ErrorUnico(Partida(traslados: [], retenciones: Isr(0.1m))));
        Assert.Equal(
            ("partidas.0.objetoImp", "Una partida con objeto de impuesto 01 no lleva impuestos."),
            ErrorUnico(Partida(objetoImp: "01")));
        Assert.Equal(
            ("partidas.0.objetoImp", "Una partida con objeto de impuesto 03 no lleva impuestos."),
            ErrorUnico(Partida(objetoImp: "03", traslados: [], retenciones: Isr(0.1m))));
        Assert.Equal(
            ("partidas.0.objetoImp", "ZURQEN admite los objetos de impuesto 01, 02, 03 y 04."),
            ErrorUnico(Partida(objetoImp: "05")));
    }

    public static TheoryData<string, string, string?> NoSonTraslados => new()
    {
        { "001", "Tasa", "0.16" },
        { "003", "Tasa", "0.08" },
        { "002", "Cuota", "0.16" },
        { "002", "Tasa", null },
        { "002", "Exento", "0" },
        { "002", "Tasa", "-0.01" },
        { "002", "Tasa", "1.01" },
        { "002", "Tasa", "0.1600001" },
    };

    [Theory]
    [MemberData(nameof(NoSonTraslados))]
    public void Solo_se_traslada_iva_con_tasa_o_exento(string impuesto, string factor, string? tasa) =>
        Assert.Equal(
            ("partidas.0.traslados", "Hay un impuesto, un factor o una tasa que no se admite aquí."),
            ErrorUnico(Partida(traslados: [new(impuesto, factor, tasa is null ? null : Dec(tasa))])));

    [Theory]
    [InlineData("001", "Exento", null)]
    [InlineData("002", "Exento", null)]
    [InlineData("003", "Tasa", "0.08")]
    [InlineData("001", "Tasa", "1.01")]
    public void Solo_se_retienen_isr_e_iva_con_tasa(string impuesto, string factor, string? tasa) =>
        Assert.Equal(
            ("partidas.0.retenciones", "Hay un impuesto, un factor o una tasa que no se admite aquí."),
            ErrorUnico(Partida(retenciones: new ImpuestoPorCalcular(impuesto, factor, tasa is null ? null : Dec(tasa)))));

    [Fact]
    public void Un_impuesto_va_una_sola_vez_en_cada_lista()
    {
        Assert.Equal(
            ("partidas.0.traslados", "Hay un impuesto repetido en la partida."),
            ErrorUnico(Partida(traslados: [Iva(0.16m), IvaExento])));
        Assert.Equal(
            ("partidas.0.retenciones", "Hay un impuesto repetido en la partida."),
            ErrorUnico(Partida(retenciones: [Isr(0.1m), Isr(0.0125m)])));
    }

    [Fact]
    public void El_total_cabe_en_la_base()
    {
        const decimal precio = 999_999_999_999m;
        var exenta = Partida(10_000m, precio, traslados: [IvaExento]);

        Assert.True(Calcular(exenta).EsExito);
        Assert.Equal(
            ("partidas", "El total es demasiado grande. Revisa las cantidades y los precios."),
            ErrorUnico(exenta, exenta));
        Assert.Equal("partidas", ErrorUnico(Partida(10_000m, precio)).Campo);
    }

    private static decimal Dec(string texto) => decimal.Parse(texto, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Un número mayor que cero con entre 0 y 6 decimales.</summary>
    private static decimal Numero(Random azar, int maximo)
    {
        var numero = Math.Round((decimal)azar.NextDouble() * maximo, azar.Next(7));
        return numero == 0m ? 1m : numero;
    }

    /// <summary>
    /// De la guía de llenado: el límite inferior trunca a centavos y el superior redondea hacia arriba, con cada dato movido
    /// media unidad de su último decimal. La tasa de un impuesto no se mueve.
    /// </summary>
    private static void AssertEntreLimites(decimal a, decimal b, int? decimalesDeB, decimal importe)
    {
        const decimal ajuste = 0.000000000001m;
        var mitadDeA = Mitad(a.Scale);
        var mitadDeB = decimalesDeB is { } d ? Mitad(d) : 0m;
        var inferior = Math.Floor((a - mitadDeA) * (b - mitadDeB) * 100m) / 100m;
        var superior = Math.Ceiling((a + mitadDeA - ajuste) * (b + mitadDeB - (decimalesDeB is null ? 0m : ajuste)) * 100m) / 100m;
        Assert.InRange(importe, inferior, superior);
    }

    private static decimal Mitad(int decimales) => (decimal)Math.Pow(10, -decimales) / 2m;
}
