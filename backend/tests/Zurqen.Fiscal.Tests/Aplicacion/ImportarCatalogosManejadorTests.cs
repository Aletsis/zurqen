using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Aplicacion.Catalogos;
using Zurqen.Fiscal.Dominio.Catalogos;
using Zurqen.Fiscal.Tests.Soporte;

namespace Zurqen.Fiscal.Tests.Aplicacion;

/// <summary>RF-FIS-01: importación idempotente de los catálogos.</summary>
public sealed class ImportarCatalogosManejadorTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 17, 18, 0, 0, TimeSpan.Zero);
    private const string Ruta = "/descargas/sat/catCFDI_V_4_20261204.xls";

    private readonly AlmacenEnMemoria almacen = new();

    private ImportarCatalogosManejador Manejador(ILibroDeCatalogos libro) => new(libro, almacen, new RelojFijo(Ahora));

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task Sin_archivo_pide_la_ruta(string? archivo)
    {
        var libro = new LibroEnMemoria();

        var resultado = await Manejador(libro).ManejarAsync(new ImportarCatalogos(archivo), default);

        var error = Assert.IsType<ErrorDeValidacion>(resultado.Error);
        Assert.Equal(["Indica la ruta del catCFDI.xls del SAT."], error.Errores["archivo"]);
        Assert.Null(libro.RutaLeida);
    }

    [Fact]
    public async Task Un_archivo_que_no_se_puede_leer_no_guarda_nada()
    {
        var resultado = await Manejador(new LibroEnMemoria(error: ErrorDeValidacion.EnCampo("archivo", "No existe.")))
            .ManejarAsync(new ImportarCatalogos(Ruta), default);

        Assert.Equal(["No existe."], Assert.IsType<ErrorDeValidacion>(resultado.Error).Errores["archivo"]);
        Assert.Empty(almacen.Importaciones);
    }

    [Fact]
    public async Task Un_archivo_con_otra_forma_no_guarda_nada()
    {
        var resultado = await Manejador(new LibroEnMemoria([new HojaDeCalculo("c_FormaPago", [])]))
            .ManejarAsync(new ImportarCatalogos(Ruta), default);

        Assert.IsType<ErrorDeValidacion>(resultado.Error);
        Assert.Empty(almacen.Importaciones);
        Assert.Empty(almacen.Claves);
    }

    [Fact]
    public async Task La_primera_vez_todo_es_nuevo_y_queda_registrada_la_version_del_SAT()
    {
        var libro = new LibroEnMemoria();

        var resultado = await Manejador(libro).ManejarAsync(new ImportarCatalogos(Ruta), default);

        Assert.Equal(Ruta, libro.RutaLeida);
        Assert.DoesNotContain("c_Meses", libro.HojasPedidas);
        var importados = resultado.Valor;
        Assert.Equal(Enum.GetValues<CatalogoSat>().Length, importados.Count);
        Assert.All(importados, i => Assert.Equal((i.Filas, 0), (i.Nuevas, i.Cambiadas)));
        Assert.Equal(new CatalogoImportado(CatalogoSat.CodigoPostal, "1", "8", new DateOnly(2026, 1, 22), 7, 7, 0),
            importados.Single(i => i.Catalogo == CatalogoSat.CodigoPostal));
        Assert.Equal(importados.Sum(i => i.Filas), almacen.Claves.Count);
        Assert.All(almacen.Claves, c => Assert.Equal(Ahora, c.ActualizadaEn));
        var registro = almacen.Importaciones.Single(i => i.Catalogo == CatalogoSat.CodigoPostal);
        Assert.Equal(("catCFDI_V_4_20261204.xls", "1", "8", (DateOnly?)new DateOnly(2026, 1, 22), 7, 7, 0),
            (registro.Archivo, registro.Version, registro.Revision, registro.PublicadoEl, registro.Filas, registro.Nuevas,
                registro.Cambiadas));
    }

    [Fact]
    public async Task Volver_a_importar_el_mismo_archivo_no_duplica_ni_cambia_nada()
    {
        await Manejador(new LibroEnMemoria()).ManejarAsync(new ImportarCatalogos(Ruta), default);
        var filas = almacen.Claves.Count;

        var otraVez = await Manejador(new LibroEnMemoria()).ManejarAsync(new ImportarCatalogos(Ruta), default);

        Assert.All(otraVez.Valor, i => Assert.Equal((0, 0), (i.Nuevas, i.Cambiadas)));
        Assert.Equal(filas, almacen.Claves.Count);
        Assert.Equal(2 * Enum.GetValues<CatalogoSat>().Length, almacen.Importaciones.Count);
    }

    [Fact]
    public async Task Una_version_nueva_actualiza_lo_que_cambio_y_agrega_lo_nuevo()
    {
        await Manejador(new LibroEnMemoria()).ManejarAsync(new ImportarCatalogos(Ruta), default);
        var hojas = LibroEnMemoria.DelExtracto()
            .Select(h => h.Nombre != "c_MetodoPago" ? h : h with
            {
                Filas = [.. h.Filas.Take(6), ["PUE", "Pago en una exhibición", new DateTime(2022, 1, 1)],
                    ["PPD", "Pago en parcialidades o diferido", new DateTime(2022, 1, 1)],
                    ["PIP", "Pago inicial y parcialidades", new DateTime(2027, 1, 1)]],
            })
            .ToList();

        var resultado = await Manejador(new LibroEnMemoria(hojas)).ManejarAsync(new ImportarCatalogos(Ruta), default);

        var metodo = resultado.Valor.Single(i => i.Catalogo == CatalogoSat.MetodoPago);
        Assert.Equal((3, 1, 1), (metodo.Filas, metodo.Nuevas, metodo.Cambiadas));
        Assert.Equal("Pago en una exhibición",
            almacen.Claves.Single(c => c.Catalogo == CatalogoSat.MetodoPago && c.Clave == "PUE").Descripcion);
    }
}
