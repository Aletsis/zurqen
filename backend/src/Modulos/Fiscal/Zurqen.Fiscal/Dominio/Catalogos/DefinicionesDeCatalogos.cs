using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Fiscal.Dominio.Catalogos;

/// <summary>Cómo se lee un catálogo de su hoja del <c>catCFDI.xls</c>.</summary>
/// <param name="Hoja">Nombre de la hoja; un catálogo partido en varias usa <c>&lt;Hoja&gt;_Parte_N</c>.</param>
/// <param name="Encabezado">Texto normalizado de la celda que marca la fila de encabezados.</param>
internal sealed record DefinicionDeCatalogo(
    CatalogoSat Catalogo,
    string Hoja,
    string Encabezado,
    Func<FilaDeCatalogo, LecturaDelLibro, ContenidoDeFila?> Leer)
{
    public bool EsSuHoja(string nombre) =>
        string.Equals(nombre, Hoja, StringComparison.OrdinalIgnoreCase)
        || nombre.StartsWith(Hoja + "_Parte_", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Los catálogos que importa la V1 (RF-FIS-01) y lo que se toma de cada columna. Los nombres de columna son los
/// encabezados del SAT normalizados con <see cref="TextoDeBusqueda"/> ("c_FormaPago" es "c formapago"). El estado va
/// antes que el código postal: la descripción de cada código postal es el nombre de su estado.
/// </summary>
internal static class DefinicionesDeCatalogos
{
    private const string Descripcion = "descripcion";

    public static IReadOnlyList<DefinicionDeCatalogo> Todas =>
    [
        Simple(CatalogoSat.RegimenFiscal, "c_RegimenFiscal", 3, f => new()
        {
            ["fisica"] = f.SiNo("fisica"),
            ["moral"] = f.SiNo("moral"),
        }),
        Simple(CatalogoSat.UsoCfdi, "c_UsoCFDI", null, f => new()
        {
            ["fisica"] = f.SiNo("fisica"),
            ["moral"] = f.SiNo("moral"),
            ["regimenesReceptor"] = Lista(f.Texto("regimen fiscal receptor")),
        }),
        new(CatalogoSat.ClaveProdServ, "c_ClaveProdServ", "c claveprodserv", (f, _) =>
            f.Clave("c claveprodserv", 8) is not { } clave
                ? null
                : new ContenidoDeFila(clave, f.TextoObligatorio(Descripcion), Atributos(
                    ("incluirIva", f.Texto("incluir iva trasladado")),
                    ("incluirIeps", f.Texto("incluir ieps trasladado")),
                    ("complemento", f.Texto("complemento que debe incluir")),
                    ("estimuloFranjaFronteriza", f.Texto("estimulo franja fronteriza")),
                    ("palabrasSimilares", f.Texto("palabras similares"))),
                    TextoExtra: f.Texto("palabras similares"))),
        new(CatalogoSat.ClaveUnidad, "c_ClaveUnidad", "c claveunidad", (f, _) =>
            f.Clave("c claveunidad") is not { } clave
                ? null
                : new ContenidoDeFila(clave, f.TextoObligatorio("nombre"), Atributos(
                    ("descripcion", f.Texto(Descripcion)),
                    ("simbolo", f.Texto("simbolo"))))),
        new(CatalogoSat.Estado, "c_Estado", "c estado", (f, _) =>
            f.Clave("c estado") is not { } clave
                ? null
                : new ContenidoDeFila(clave, f.TextoObligatorio("nombre del estado"),
                    Atributos(("pais", f.TextoObligatorio("c pais"))),
                    Identidad: $"{f.TextoObligatorio("c pais")}|{clave}")),
        new(CatalogoSat.CodigoPostal, "c_CodigoPostal", "c codigopostal", (f, libro) =>
            f.Clave("c codigopostal", 5) is not { } clave
                ? null
                : new ContenidoDeFila(clave, libro.NombreDeEstado(f.TextoObligatorio("c estado")), Atributos(
                    ("estado", f.Texto("c estado")),
                    ("municipio", f.Clave("c municipio", 3)),
                    ("localidad", f.Clave("c localidad", 2)),
                    ("estimuloFranjaFronteriza", f.Texto("estimulo franja fronteriza")),
                    ("husoHorario", f.Texto("descripcion del huso horario")),
                    ("veranoMes", f.Texto("mes inicio horario verano")),
                    ("veranoDia", f.Texto("dia inicio horario verano")),
                    ("veranoHora", f.Texto("dia inicio horario verano#2")),
                    ("veranoDiferencia", f.Texto("diferencia horaria verano")),
                    ("inviernoMes", f.Texto("mes inicio horario invierno")),
                    ("inviernoDia", f.Texto("dia inicio horario invierno")),
                    ("inviernoHora", f.Texto("dia inicio horario invierno#2")),
                    ("inviernoDiferencia", f.Texto("diferencia horaria invierno"))))),
        Simple(CatalogoSat.FormaPago, "c_FormaPago", 2, f => Atributos(("bancarizado", f.Texto("bancarizado")))),
        Simple(CatalogoSat.MetodoPago, "c_MetodoPago", null),
        Simple(CatalogoSat.Moneda, "c_Moneda", null, f => Atributos(
            ("decimales", f.Texto("decimales")),
            ("porcentajeVariacion", f.Texto("porcentaje variacion")))),
        Simple(CatalogoSat.Impuesto, "c_Impuesto", 3, f => new()
        {
            ["retencion"] = f.SiNo("retencion"),
            ["traslado"] = f.SiNo("traslado"),
            ["ambito"] = f.TextoObligatorio("local o federal"),
        }),
        new(CatalogoSat.TipoFactor, "c_TipoFactor", "c tipofactor", (f, _) =>
            f.Clave("c tipofactor") is not { } clave ? null : new ContenidoDeFila(clave, clave, Atributos())),
        new(CatalogoSat.TasaOCuota, "c_TasaOCuota", "c tasaocuota", (f, _) => TasaOCuota(f)),
        Simple(CatalogoSat.ObjetoImp, "c_ObjetoImp", 2),
        Simple(CatalogoSat.TipoDeComprobante, "c_TipoDeComprobante", null,
            f => Atributos(("valorMaximo", f.Texto("valor maximo")))),
        Simple(CatalogoSat.Exportacion, "c_Exportacion", 2),
        Simple(CatalogoSat.TipoRelacion, "c_TipoRelacion", 2),
    ];

    public static bool EsHojaDeInteres(string nombre) => Todas.Any(d => d.EsSuHoja(nombre));

    /// <summary>Clave en la columna con el nombre del catálogo y descripción en "Descripción".</summary>
    private static DefinicionDeCatalogo Simple(
        CatalogoSat catalogo,
        string hoja,
        int? ancho,
        Func<FilaDeCatalogo, Dictionary<string, string>>? atributos = null)
    {
        var columnaClave = TextoDeBusqueda.Normalizar(hoja);
        return new DefinicionDeCatalogo(catalogo, hoja, columnaClave, (f, _) =>
            f.Clave(columnaClave, ancho) is not { } clave
                ? null
                : new ContenidoDeFila(clave, f.TextoObligatorio(Descripcion), atributos?.Invoke(f) ?? Atributos()));
    }

    /// <summary>
    /// c_TasaOCuota no tiene clave: cada fila es un valor fijo o un rango de un impuesto y un factor. La clave es el
    /// valor máximo, como lo lleva el atributo TasaOCuota del CFDI, y la identidad junta todo lo que distingue a la fila.
    /// </summary>
    private static ContenidoDeFila? TasaOCuota(FilaDeCatalogo f)
    {
        if (f.Texto("rango o fijo") is not { } tipo)
        {
            return null;
        }

        var maximo = f.Decimal6("valor maximo")
            ?? throw new FormatoDelArchivoException($"Falta valor máximo en la {f.Ubicacion}.");
        var minimo = f.Decimal6("valor minimo");
        var impuesto = f.TextoObligatorio("impuesto");
        var factor = f.TextoObligatorio("factor");
        var traslado = f.SiNo("traslado");
        var retencion = f.SiNo("retencion");
        var uso = (traslado, retencion) switch
        {
            ("true", "true") => "traslado y retención",
            ("true", _) => "traslado",
            _ => "retención",
        };
        var valor = minimo is null ? maximo : $"de {minimo} a {maximo}";
        return new ContenidoDeFila(
            maximo,
            $"{impuesto} {factor.ToLowerInvariant()} {valor}, {uso}",
            Atributos(
                ("tipo", tipo),
                ("minimo", minimo),
                ("maximo", maximo),
                ("impuesto", impuesto),
                ("factor", factor),
                ("traslado", traslado),
                ("retencion", retencion)),
            Identidad: string.Join('|', impuesto, factor, tipo, minimo, maximo, traslado, retencion));
    }

    /// <summary>"601, 603,606" → "601,603,606".</summary>
    private static string Lista(string? texto) =>
        string.Join(',', (texto ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Solo los atributos con valor: una celda vacía no se guarda.</summary>
    private static Dictionary<string, string> Atributos(params (string Nombre, string? Valor)[] pares) =>
        pares.Where(p => p.Valor is not null).ToDictionary(p => p.Nombre, p => p.Valor!);
}
