using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Aplicacion.Catalogos;
using Zurqen.Fiscal.Endpoints.Consola;

namespace Zurqen.Fiscal.Tests.Endpoints;

/// <summary>El comando <c>importar-catalogos</c> solo traduce argumentos al caso de uso y su resultado a texto.</summary>
public sealed class ImportarCatalogosComandoTests
{
    private sealed class Manejador(Resultado<IReadOnlyList<CatalogoImportado>> resultado)
        : IManejador<ImportarCatalogos, IReadOnlyList<CatalogoImportado>>
    {
        public ImportarCatalogos? Recibido { get; private set; }

        public Task<Resultado<IReadOnlyList<CatalogoImportado>>> ManejarAsync(ImportarCatalogos comando, CancellationToken ct)
        {
            Recibido = comando;
            return Task.FromResult(resultado);
        }
    }

    private static async Task<(int Codigo, string Salida, string Errores, ImportarCatalogos? Recibido)> Ejecutar(
        Resultado<IReadOnlyList<CatalogoImportado>> resultado, params string[] argumentos)
    {
        var manejador = new Manejador(resultado);
        await using var servicios = new ServiceCollection()
            .AddSingleton<IManejador<ImportarCatalogos, IReadOnlyList<CatalogoImportado>>>(manejador)
            .BuildServiceProvider();
        var salida = new StringWriter();
        var errores = new StringWriter();
        var codigo = await new ImportarCatalogosComando().EjecutarAsync(
            servicios, new ConfigurationBuilder().AddCommandLine(argumentos).Build(), salida, errores, default);
        return (codigo, salida.ToString(), errores.ToString(), manejador.Recibido);
    }

    [Fact]
    public void Se_llama_importar_catalogos_y_explica_su_argumento()
    {
        var comando = new ImportarCatalogosComando();

        Assert.Equal("importar-catalogos", comando.Nombre);
        Assert.Contains("--archivo", comando.Descripcion);
        Assert.Contains("zurqen_catalogos", comando.Descripcion);
    }

    [Fact]
    public async Task Resume_cada_catalogo_importado()
    {
        IReadOnlyList<CatalogoImportado> importados =
        [
            new(CatalogoSat.CodigoPostal, "1", "8", new DateOnly(2026, 1, 22), 95760, 3, 2),
            new(CatalogoSat.FormaPago, "1", "0", null, 22, 0, 0),
        ];

        var (codigo, salida, errores, recibido) = await Ejecutar(
            Resultado<IReadOnlyList<CatalogoImportado>>.Exito(importados), "--archivo", "/sat/catCFDI.xls");

        Assert.Equal(0, codigo);
        Assert.Equal("/sat/catCFDI.xls", recibido!.Archivo);
        Assert.Equal(
            "Leyendo el archivo del SAT…" + Environment.NewLine
            + "CodigoPostal: versión 1.8, publicado el 22/01/2026; 95760 filas, 3 nuevas, 2 cambiadas." + Environment.NewLine
            + "FormaPago: versión 1.0; 22 filas, 0 nuevas, 0 cambiadas." + Environment.NewLine
            + "Listo: 2 catálogos importados." + Environment.NewLine,
            salida);
        Assert.Empty(errores);
    }

    [Fact]
    public async Task Un_error_de_validacion_se_explica_con_el_argumento()
    {
        var (codigo, _, errores, recibido) = await Ejecutar(
            ErrorDeValidacion.EnCampo("archivo", "Indica la ruta del catCFDI.xls del SAT."));

        Assert.Equal(1, codigo);
        Assert.Null(recibido!.Archivo);
        Assert.Equal("--archivo: Indica la ruta del catCFDI.xls del SAT." + Environment.NewLine, errores);
    }

    [Fact]
    public async Task Otro_error_se_explica_con_su_mensaje()
    {
        var (codigo, _, errores, _) = await Ejecutar(new ErrorDeRegla("No se pudo."), "--archivo", "x.xls");

        Assert.Equal(1, codigo);
        Assert.Equal("No se pudo." + Environment.NewLine, errores);
    }
}
