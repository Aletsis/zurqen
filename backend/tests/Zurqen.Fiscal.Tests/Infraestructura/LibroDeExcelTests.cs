using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Dominio.Catalogos;
using Zurqen.Fiscal.Infraestructura.Catalogos;
using Zurqen.Fiscal.Tests.Soporte;

namespace Zurqen.Fiscal.Tests.Infraestructura;

/// <summary>El lector entrega las celdas del libro con los mismos tipos que el extracto del SAT.</summary>
public sealed class LibroDeExcelTests : IDisposable
{
    private readonly string carpeta = Directory.CreateTempSubdirectory("zurqen-catalogos-").FullName;

    public void Dispose() => Directory.Delete(carpeta, recursive: true);

    [Fact]
    public async Task Lee_solo_las_hojas_pedidas_con_sus_celdas()
    {
        var ruta = Path.Combine(carpeta, "extracto.xlsx");
        LibroXlsx.Escribir(ruta, ExtractoDelSat.Hojas);

        var hojas = (await new LibroDeExcel().LeerAsync(ruta, InterpreteDeCatalogos.EsHojaDeInteres, default)).Valor;

        Assert.DoesNotContain(hojas, h => h.Nombre == "c_Meses");
        var esperadas = ExtractoDelSat.Hojas.Where(h => InterpreteDeCatalogos.EsHojaDeInteres(h.Hoja)).ToList();
        Assert.Equal(esperadas.Select(h => h.Hoja), hojas.Select(h => h.Nombre));
        var regimen = hojas.Single(h => h.Nombre == "c_RegimenFiscal").Filas;
        Assert.Equal([601.0d, "General de Ley Personas Morales", "No", "Sí", new DateTime(2022, 1, 1), null],
            regimen[6]);
        // Lo leído se interpreta igual que el extracto.
        Assert.Equal(
            InterpreteDeCatalogos.Interpretar(LibroEnMemoria.DelExtracto()).Valor.Sum(c => c.Claves.Count),
            InterpreteDeCatalogos.Interpretar(hojas).Valor.Sum(c => c.Claves.Count));
    }

    [Fact]
    public async Task Deja_de_leer_si_se_cancela()
    {
        var ruta = Path.Combine(carpeta, "extracto.xlsx");
        LibroXlsx.Escribir(ruta, ExtractoDelSat.Hojas);

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => new LibroDeExcel().LeerAsync(ruta, _ => true, new CancellationToken(canceled: true)));
    }

    [Fact]
    public async Task Un_archivo_que_no_existe_es_un_error_de_validacion()
    {
        var ruta = Path.Combine(carpeta, "no-existe.xls");

        var error = Assert.IsType<ErrorDeValidacion>((await new LibroDeExcel().LeerAsync(ruta, _ => true, default)).Error);

        Assert.Equal([$"No existe el archivo {ruta}."], error.Errores["archivo"]);
    }

    [Fact]
    public async Task Un_archivo_que_no_es_de_Excel_es_un_error_de_validacion()
    {
        var ruta = Path.Combine(carpeta, "catalogo.xls");
        await File.WriteAllTextAsync(ruta, "esto no es un libro de Excel");

        var error = Assert.IsType<ErrorDeValidacion>((await new LibroDeExcel().LeerAsync(ruta, _ => true, default)).Error);

        Assert.Equal(["catalogo.xls no es un libro de Excel que se pueda leer."], error.Errores["archivo"]);
    }
}
