using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Contratos.Impuestos;

namespace Zurqen.Fiscal.Dominio.Impuestos;

/// <summary>RF-FIS-02, RF-FIS-03 y RNF-EXA-01. Sin estado ni consultas: los mismos datos dan siempre los mismos importes.</summary>
public sealed class CalculadoraDeImpuestos : ICalculadoraDeImpuestos
{
    /// <summary>Lo que cabe en numeric(18,6): cantidades y precios.</summary>
    public const decimal DatoMaximo = 999_999_999_999.999999m;

    /// <summary>Lo que cabe en numeric(18,2): los importes de un documento.</summary>
    public const decimal ImporteMaximo = 9_999_999_999_999_999.99m;

    private const int DecimalesDeDatos = 6;

    public Resultado<DocumentoCalculado> Calcular(IReadOnlyList<PartidaPorCalcular> partidas)
    {
        if (partidas.Count == 0)
        {
            return ErrorDeValidacion.EnCampo("partidas", "Agrega al menos una partida.");
        }

        if (ErrorDeValidacion.Unir([.. partidas.Select((p, i) => Revisar(p)?.Dentro($"partidas.{i}"))]) is { } error)
        {
            return error;
        }

        var calculadas = partidas.Select(Calcular).ToList();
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
        var trasladado = traslados.Sum(t => t.Importe ?? 0m);
        var retenido = retenciones.Sum(r => r.Importe);

        return subtotal + trasladado > ImporteMaximo
            ? ErrorDeValidacion.EnCampo("partidas", "El total es demasiado grande. Revisa las cantidades y los precios.")
            : new DocumentoCalculado(
                calculadas, subtotal, traslados, retenciones, trasladado, retenido, subtotal + trasladado - retenido);
    }

    private static PartidaCalculada Calcular(PartidaPorCalcular partida)
    {
        var importe = Redondear(partida.Cantidad * partida.ValorUnitario);
        return new PartidaCalculada(importe, Aplicar(partida.Traslados), Aplicar(partida.Retenciones));

        List<ImpuestoCalculado> Aplicar(IReadOnlyList<ImpuestoPorCalcular> impuestos) =>
            [.. impuestos.Select(i => new ImpuestoCalculado(
                i.Impuesto, i.Factor, i.Tasa, importe, i.Tasa is { } tasa ? Redondear(importe * tasa) : null))];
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
            errorDeDatos is null && Redondear(partida.Cantidad * partida.ValorUnitario) == 0m
                ? ErrorDeValidacion.EnCampo("cantidad", "El importe de la partida es menor a un centavo.")
                : null,
            RevisarObjeto(partida),
            RevisarImpuestos(partida.Traslados, "traslados", EsTrasladoValido),
            RevisarImpuestos(partida.Retenciones, "retenciones", EsRetencionValida));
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
