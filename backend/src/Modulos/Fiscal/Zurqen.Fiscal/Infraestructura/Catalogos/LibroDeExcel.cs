using System.Text;
using ExcelDataReader;
using ExcelDataReader.Exceptions;
using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Aplicacion.Catalogos;
using Zurqen.Fiscal.Dominio.Catalogos;

namespace Zurqen.Fiscal.Infraestructura.Catalogos;

/// <summary>Lee el libro del SAT con ExcelDataReader (.xls de Excel 97-2003 y también .xlsx).</summary>
public sealed class LibroDeExcel : ILibroDeCatalogos
{
    private const string Campo = "archivo";

    static LibroDeExcel() =>
        // El .xls usa la página de códigos 1252, que .NET no trae registrada.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public Task<Resultado<IReadOnlyList<HojaDeCalculo>>> LeerAsync(
        string ruta, Func<string, bool> incluir, CancellationToken ct)
    {
        if (!File.Exists(ruta))
        {
            return Task.FromResult<Resultado<IReadOnlyList<HojaDeCalculo>>>(
                ErrorDeValidacion.EnCampo(Campo, $"No existe el archivo {ruta}."));
        }

        try
        {
            using var flujo = File.OpenRead(ruta);
            using var lector = ExcelReaderFactory.CreateReader(flujo);
            var hojas = new List<HojaDeCalculo>();
            do
            {
                ct.ThrowIfCancellationRequested();
                if (!incluir(lector.Name))
                {
                    continue;
                }

                var filas = new List<object?[]>();
                while (lector.Read())
                {
                    var celdas = new object?[lector.FieldCount];
                    lector.GetValues(celdas!);
                    filas.Add(celdas);
                }

                hojas.Add(new HojaDeCalculo(lector.Name, filas));
            }
            while (lector.NextResult());

            return Task.FromResult<Resultado<IReadOnlyList<HojaDeCalculo>>>(hojas);
        }
        catch (Exception e) when (e is ExcelReaderException or InvalidDataException)
        {
            return Task.FromResult<Resultado<IReadOnlyList<HojaDeCalculo>>>(
                ErrorDeValidacion.EnCampo(Campo, $"{Path.GetFileName(ruta)} no es un libro de Excel que se pueda leer."));
        }
    }
}
