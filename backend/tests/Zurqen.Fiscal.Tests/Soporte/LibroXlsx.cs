using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace Zurqen.Fiscal.Tests.Soporte;

/// <summary>
/// Escribe un .xlsx mínimo (textos compartidos, números y fechas con formato de fecha) para probar el lector con las
/// mismas celdas del extracto del SAT, sin guardar un binario en el repositorio.
/// </summary>
internal static class LibroXlsx
{
    public static void Escribir(string ruta, IReadOnlyList<(string Hoja, object?[][] Filas)> hojas)
    {
        var textos = new List<string>();
        var indice = new Dictionary<string, int>(StringComparer.Ordinal);
        int Texto(string s)
        {
            if (!indice.TryGetValue(s, out var i))
            {
                i = textos.Count;
                indice[s] = i;
                textos.Add(s);
            }

            return i;
        }

        using var zip = ZipFile.Open(ruta, ZipArchiveMode.Create);
        var hojasXml = hojas.Select((h, n) => (Nombre: $"xl/worksheets/sheet{n + 1}.xml", Xml: Hoja(h.Filas, Texto))).ToList();

        Agregar(zip, "[Content_Types].xml", $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
            <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
            <Default Extension="xml" ContentType="application/xml"/>
            <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
            <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
            <Override PartName="/xl/sharedStrings.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sharedStrings+xml"/>
            {string.Concat(hojasXml.Select(h => $"<Override PartName=\"/{h.Nombre}\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>"))}
            </Types>
            """);
        Agregar(zip, "_rels/.rels", """
            <?xml version="1.0" encoding="UTF-8"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
            <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
            </Relationships>
            """);
        Agregar(zip, "xl/workbook.xml", $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
            <sheets>{string.Concat(hojas.Select((h, n) => $"<sheet name=\"{SecurityElement.Escape(h.Hoja)}\" sheetId=\"{n + 1}\" r:id=\"rId{n + 1}\"/>"))}</sheets>
            </workbook>
            """);
        Agregar(zip, "xl/_rels/workbook.xml.rels", $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
            {string.Concat(hojas.Select((_, n) => $"<Relationship Id=\"rId{n + 1}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet{n + 1}.xml\"/>"))}
            <Relationship Id="rIdEstilos" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
            <Relationship Id="rIdTextos" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/sharedStrings" Target="sharedStrings.xml"/>
            </Relationships>
            """);
        Agregar(zip, "xl/styles.xml", """
            <?xml version="1.0" encoding="UTF-8"?>
            <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
            <cellXfs count="2"><xf numFmtId="0"/><xf numFmtId="14" applyNumberFormat="1"/></cellXfs>
            </styleSheet>
            """);
        foreach (var (nombre, xml) in hojasXml)
        {
            Agregar(zip, nombre, xml);
        }

        Agregar(zip, "xl/sharedStrings.xml", $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <sst xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" count="{textos.Count}" uniqueCount="{textos.Count}">
            {string.Concat(textos.Select(t => $"<si><t xml:space=\"preserve\">{SecurityElement.Escape(t)}</t></si>"))}
            </sst>
            """);
    }

    private static string Hoja(object?[][] filas, Func<string, int> texto)
    {
        var xml = new StringBuilder("""<?xml version="1.0" encoding="UTF-8"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>""");
        for (var i = 0; i < filas.Length; i++)
        {
            xml.Append(CultureInfo.InvariantCulture, $"<row r=\"{i + 1}\">");
            for (var j = 0; j < filas[i].Length; j++)
            {
                var referencia = $"{(char)('A' + j)}{i + 1}";
                xml.Append(filas[i][j] switch
                {
                    null => "",
                    string s => $"<c r=\"{referencia}\" t=\"s\"><v>{texto(s)}</v></c>",
                    double d => $"<c r=\"{referencia}\"><v>{d.ToString(CultureInfo.InvariantCulture)}</v></c>",
                    DateTime f => $"<c r=\"{referencia}\" s=\"1\"><v>{f.ToOADate().ToString(CultureInfo.InvariantCulture)}</v></c>",
                    var otro => throw new ArgumentException($"Celda sin escritor: {otro.GetType().Name}"),
                });
            }

            xml.Append("</row>");
        }

        return xml.Append("</sheetData></worksheet>").ToString();
    }

    private static void Agregar(ZipArchive zip, string nombre, string contenido)
    {
        using var flujo = zip.CreateEntry(nombre).Open();
        flujo.Write(Encoding.UTF8.GetBytes(contenido.TrimStart()));
    }
}
