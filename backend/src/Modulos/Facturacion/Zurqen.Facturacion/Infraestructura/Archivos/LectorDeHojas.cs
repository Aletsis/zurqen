using System.IO.Compression;
using System.Text;
using ExcelDataReader;
using ExcelDataReader.Exceptions;
using Zurqen.Facturacion.Aplicacion.Facturas;

namespace Zurqen.Facturacion.Infraestructura.Archivos;

/// <summary>Con ExcelDataReader, que no ejecuta macros ni fórmulas: usa el último valor calculado.</summary>
public sealed class LectorDeHojas : ILectorDeHojas
{
    /// <summary>Un .xlsx es un zip: uno pequeño puede crecer mucho al abrirse.</summary>
    public const long BytesMaximosAlAbrir = 50 * 1024 * 1024;

    /// <summary>El español de Windows, en que Excel guarda los CSV.</summary>
    private const int Windows1252 = 1252;

    static LectorDeHojas() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public IReadOnlyList<FilaDeArchivo>? Leer(byte[] contenido, int maximo)
    {
        try
        {
            using var lector = Abrir(contenido);
            var filas = new List<FilaDeArchivo>();
            for (var numero = 1; filas.Count < maximo && lector.Read(); numero++)
            {
                var celdas = Enumerable.Range(0, lector.FieldCount).Select(lector.GetValue).ToList();
                if (celdas.Any(c => !string.IsNullOrWhiteSpace(c?.ToString())))
                {
                    filas.Add(new FilaDeArchivo(numero, celdas));
                }
            }

            return filas;
        }
        catch (Exception e) when (e is ExcelReaderException or InvalidDataException)
        {
            return null;
        }
    }

    private static IExcelDataReader Abrir(byte[] contenido)
    {
        var flujo = new MemoryStream(contenido, writable: false);
        if (contenido.AsSpan().StartsWith("PK"u8))
        {
            using (var zip = new ZipArchive(flujo, ZipArchiveMode.Read, leaveOpen: true))
            {
                if (zip.Entries.Sum(e => e.Length) > BytesMaximosAlAbrir)
                {
                    throw new InvalidDataException("El libro es demasiado grande.");
                }
            }

            flujo.Position = 0;
            return ExcelReaderFactory.CreateReader(flujo);
        }

        ReadOnlySpan<byte> excel97 = [0xD0, 0xCF, 0x11, 0xE0];
        return contenido.AsSpan().StartsWith(excel97)
            ? ExcelReaderFactory.CreateReader(flujo)
            : ExcelReaderFactory.CreateCsvReader(flujo, new ExcelReaderConfiguration
            {
                FallbackEncoding = Encoding.GetEncoding(Windows1252),
                AutodetectSeparators = [',', ';', '\t'],
            });
    }
}
