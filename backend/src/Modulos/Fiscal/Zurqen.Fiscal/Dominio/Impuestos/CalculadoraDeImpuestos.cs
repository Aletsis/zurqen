using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Contratos.Impuestos;

namespace Zurqen.Fiscal.Dominio.Impuestos;

/// <summary>RF-FIS-02, RF-FIS-03, RF-FAC-12 y RNF-EXA-01. Sin estado ni consultas: los mismos datos dan siempre los mismos importes.</summary>
public sealed class CalculadoraDeImpuestos : ICalculadoraDeImpuestos
{
    /// <summary>Lo que cabe en numeric(18,6): cantidades y precios.</summary>
    public const decimal DatoMaximo = 999_999_999_999.999999m;

    /// <summary>Lo que cabe en numeric(18,2): los importes de un documento.</summary>
    public const decimal ImporteMaximo = 9_999_999_999_999_999.99m;

    private const int DecimalesDeDatos = 6;

    private const decimal Centavo = 0.01m;

    public Resultado<DocumentoCalculado> Calcular(IReadOnlyList<PartidaPorCalcular> partidas, DescuentoPorCalcular? descuento = null)
    {
        if (partidas.Count == 0)
        {
            return ErrorDeValidacion.EnCampo("partidas", "Agrega al menos una partida.");
        }

        if (ErrorDeValidacion.Unir([.. partidas.Select((p, i) => Revisar(p)?.Dentro($"partidas.{i}"))]) is { } error)
        {
            return error;
        }

        var netos = partidas.Select(p => Importe(p) - DescuentoPropio(p)).ToList();
        if (descuento is not null && RevisarDescuento(descuento, netos.Sum(), "del total") is { } descuentoInvalido)
        {
            return descuentoInvalido;
        }

        var delDocumento = descuento is null ? 0m : EnPesos(descuento, netos.Sum());
        if (delDocumento > netos.Sum(n => n - Centavo))
        {
            return ErrorDeValidacion.EnCampo("descuento", "El descuento debe dejar al menos un centavo en cada partida.");
        }

        var repartido = Repartir(delDocumento, netos);
        var calculadas = partidas.Select((p, i) => Calcular(p, DescuentoPropio(p) + repartido[i])).ToList();
        return Totalizar(calculadas, "partidas", "El total es demasiado grande. Revisa las cantidades y los precios.");
    }

    public Resultado<DocumentoCalculado> Desglosar(IReadOnlyList<VentaPorDesglosar> ventas)
    {
        if (ventas.Count == 0)
        {
            return ErrorDeValidacion.EnCampo("ventas", "Agrega al menos una venta.");
        }

        return ErrorDeValidacion.Unir([.. ventas.Select((v, i) => Revisar(v)?.Dentro($"ventas.{i}"))]) is { } error
            ? error
            : Totalizar([.. ventas.Select(Desglosar)], "ventas", "El total es demasiado grande. Revisa los importes.");
    }

    private static Resultado<DocumentoCalculado> Totalizar(IReadOnlyList<PartidaCalculada> calculadas, string campo, string demasiado)
    {
        var traslados = calculadas
            .SelectMany(p => p.Traslados)
            .GroupBy(t => (t.Impuesto, t.Factor, t.Tasa))
            .Select(g => new ImpuestoCalculado(
                g.Key.Impuesto,
                g.Key.Factor,
                g.Key.Tasa,
                g.Sum(t => t.Base),
                g.Key.Tasa is null ? null : g.Sum(t => t.Importe)))
            .ToList();
        var retenciones = calculadas
            .SelectMany(p => p.Retenciones)
            .GroupBy(r => r.Impuesto)
            .Select(g => new RetencionDelDocumento(g.Key, g.Sum(r => r.Importe ?? 0m)))
            .ToList();
        var subtotal = calculadas.Sum(p => p.Importe);
        var descontado = calculadas.Sum(p => p.Descuento);
        var trasladado = traslados.Sum(t => t.Importe ?? 0m);
        var retenido = retenciones.Sum(r => r.Importe);

        return subtotal + trasladado > ImporteMaximo
            ? ErrorDeValidacion.EnCampo(campo, demasiado)
            : new DocumentoCalculado(
                calculadas, subtotal, traslados, retenciones, trasladado, retenido, subtotal - descontado + trasladado - retenido, descontado);
    }

    /// <summary>
    /// El impuesto queda a menos de un centavo de la base por la tasa, dentro de los límites que admite el SAT.
    /// </summary>
    private static PartidaCalculada Desglosar(VentaPorDesglosar venta)
    {
        var (total, impuesto) = venta;
        var gravado = Redondear(total / (1m + (impuesto.Tasa ?? 0m)));
        return new PartidaCalculada(
            gravado,
            [
                new ImpuestoCalculado(
                    impuesto.Impuesto, impuesto.Factor, impuesto.Tasa, gravado, impuesto.Tasa is null ? null : total - gravado),
            ],
            []);
    }

    private static ErrorDeValidacion? Revisar(VentaPorDesglosar venta) =>
        ErrorDeValidacion.Unir(
            venta.Total is <= 0m or > DatoMaximo || Redondear(venta.Total) != venta.Total
                ? ErrorDeValidacion.EnCampo("total", "El total debe ser mayor que cero, con hasta 12 enteros y 2 decimales.")
                : null,
            RevisarImpuestos([venta.Traslado], "iva", EsTrasladoValido));

    private static decimal Importe(PartidaPorCalcular partida) => Redondear(partida.Cantidad * partida.ValorUnitario);

    private static decimal DescuentoPropio(PartidaPorCalcular partida) =>
        partida.Descuento is { } descuento ? EnPesos(descuento, Importe(partida)) : 0m;

    private static decimal EnPesos(DescuentoPorCalcular descuento, decimal sobre) =>
        descuento.Tipo == TipoDeDescuento.Porcentaje ? Redondear(sobre * descuento.Valor / 100m) : descuento.Valor;

    /// <summary>
    /// En proporción a cada importe y en centavos. Los que sobran al redondear van a quienes perdieron más, sin dejar a ninguna
    /// partida en cero: el SAT exige una base mayor que cero. Quien llama ya revisó que caben.
    /// </summary>
    private static decimal[] Repartir(decimal descuento, IReadOnlyList<decimal> netos)
    {
        var total = netos.Sum();
        var exactos = netos.Select(n => descuento * n / total).ToList();
        decimal[] partes = [.. exactos.Select(e => decimal.Floor(e * 100m) / 100m)];
        var porPerdida = Enumerable.Range(0, netos.Count).OrderByDescending(i => exactos[i] - partes[i]).ToList();
        for (var falta = descuento - partes.Sum(); falta > 0m;)
        {
            foreach (var i in porPerdida.Where(i => partes[i] + Centavo < netos[i]))
            {
                if (falta == 0m)
                {
                    break;
                }

                partes[i] += Centavo;
                falta -= Centavo;
            }
        }

        return partes;
    }

    private static PartidaCalculada Calcular(PartidaPorCalcular partida, decimal descuento)
    {
        var importe = Importe(partida);
        var gravado = importe - descuento;
        return new PartidaCalculada(importe, Aplicar(partida.Traslados), Aplicar(partida.Retenciones), descuento);

        List<ImpuestoCalculado> Aplicar(IReadOnlyList<ImpuestoPorCalcular> impuestos) =>
            [.. impuestos.Select(i => new ImpuestoCalculado(
                i.Impuesto, i.Factor, i.Tasa, gravado, i.Tasa is { } tasa ? Redondear(gravado * tasa) : null))];
    }

    private static decimal Redondear(decimal monto) => Math.Round(monto, 2, MidpointRounding.AwayFromZero);

    private static ErrorDeValidacion? Revisar(PartidaPorCalcular partida)
    {
        var errorDeDatos = ErrorDeValidacion.Unir(
            RevisarDato(partida.Cantidad, "cantidad", "La cantidad"),
            RevisarDato(partida.ValorUnitario, "valorUnitario", "El precio"));
        return ErrorDeValidacion.Unir(
            errorDeDatos,
            // Con un importe de cero el SAT rechaza la partida: la base de un impuesto debe ser mayor que cero.
            errorDeDatos is not null
                ? null
                : Importe(partida) == 0m
                    ? ErrorDeValidacion.EnCampo("cantidad", "El importe de la partida es menor a un centavo.")
                    : partida.Descuento is { } descuento
                        ? RevisarDescuento(descuento, Importe(partida), "de la partida")
                        : null,
            RevisarObjeto(partida),
            RevisarImpuestos(partida.Traslados, "traslados", EsTrasladoValido),
            RevisarImpuestos(partida.Retenciones, "retenciones", EsRetencionValida));
    }

    private static ErrorDeValidacion? RevisarDescuento(DescuentoPorCalcular descuento, decimal sobre, string deQue)
    {
        var valido = descuento.Tipo == TipoDeDescuento.Porcentaje
            ? descuento.Valor is > 0m and < 100m && CabeEnSeisDecimales(descuento.Valor)
            : descuento.Valor > 0m && Redondear(descuento.Valor) == descuento.Valor;
        return !valido
            ? ErrorDeValidacion.EnCampo(
                "descuento",
                descuento.Tipo == TipoDeDescuento.Porcentaje
                    ? "El descuento debe ser mayor que cero y menor que 100 %, con hasta 6 decimales."
                    : "El descuento debe ser mayor que cero, con hasta 2 decimales.")
            : EnPesos(descuento, sobre) >= sobre
                ? ErrorDeValidacion.EnCampo("descuento", $"El descuento debe ser menor que el importe {deQue}.")
                : null;
    }

    private static ErrorDeValidacion? RevisarDato(decimal valor, string campo, string nombre) =>
        valor is <= 0m or > DatoMaximo || !CabeEnSeisDecimales(valor)
            ? ErrorDeValidacion.EnCampo(
                campo, $"{nombre} debe ser mayor que cero, con hasta 12 enteros y {DecimalesDeDatos} decimales.")
            : null;

    private static ErrorDeValidacion? RevisarObjeto(PartidaPorCalcular partida)
    {
        const string campo = "objetoImp";
        return partida.ObjetoImp switch
        {
            ClavesDeImpuestos.ObjetoConImpuestos => partida.Traslados.Count == 0
                ? ErrorDeValidacion.EnCampo(campo, "Una partida con objeto de impuesto 02 lleva al menos un impuesto trasladado.")
                : null,
            "01" or "03" or "04" => partida.Traslados.Count + partida.Retenciones.Count > 0
                ? ErrorDeValidacion.EnCampo(campo, $"Una partida con objeto de impuesto {partida.ObjetoImp} no lleva impuestos.")
                : null,
            _ => ErrorDeValidacion.EnCampo(campo, "ZURQEN admite los objetos de impuesto 01, 02, 03 y 04."),
        };
    }

    private static ErrorDeValidacion? RevisarImpuestos(
        IReadOnlyList<ImpuestoPorCalcular> impuestos, string campo, Func<ImpuestoPorCalcular, bool> esValido) =>
        !impuestos.All(esValido)
            ? ErrorDeValidacion.EnCampo(campo, "Hay un impuesto, un factor o una tasa que no se admite aquí.")
            : impuestos.DistinctBy(i => i.Impuesto).Count() != impuestos.Count
                ? ErrorDeValidacion.EnCampo(campo, "Hay un impuesto repetido en la partida.")
                : null;

    private static bool EsTrasladoValido(ImpuestoPorCalcular impuesto) =>
        impuesto.Impuesto == ClavesDeImpuestos.Iva
        && (impuesto is { Factor: ClavesDeImpuestos.Exento, Tasa: null } || TieneTasaValida(impuesto));

    private static bool EsRetencionValida(ImpuestoPorCalcular impuesto) =>
        impuesto.Impuesto is ClavesDeImpuestos.Isr or ClavesDeImpuestos.Iva && TieneTasaValida(impuesto);

    private static bool TieneTasaValida(ImpuestoPorCalcular impuesto) =>
        impuesto is { Factor: ClavesDeImpuestos.Tasa, Tasa: >= 0m and <= 1m }
        && CabeEnSeisDecimales(impuesto.Tasa.Value);

    private static bool CabeEnSeisDecimales(decimal valor) => decimal.Round(valor, DecimalesDeDatos) == valor;
}
