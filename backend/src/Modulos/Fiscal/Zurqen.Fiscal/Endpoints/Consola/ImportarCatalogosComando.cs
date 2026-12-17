using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Aplicacion.Catalogos;

namespace Zurqen.Fiscal.Endpoints.Consola;

/// <summary><c>importar-catalogos --archivo catCFDI_V_4_AAAAMMDD.xls</c> (RF-FIS-01).</summary>
internal sealed class ImportarCatalogosComando : IComandoDeConsola
{
    public string Nombre => "importar-catalogos";

    public string Descripcion =>
        "Importa los catálogos del SAT que usa la V1 desde el catCFDI.xls del Anexo 20. Volver a correrlo con el mismo "
        + "archivo no cambia nada. Usa ConnectionStrings:CatalogosSat (rol zurqen_catalogos). Argumento: --archivo.";

    public async Task<int> EjecutarAsync(
        IServiceProvider servicios, IConfiguration argumentos, TextWriter salida, TextWriter errores, CancellationToken ct)
    {
        var manejador = servicios
            .GetRequiredService<IManejador<ImportarCatalogos, IReadOnlyList<CatalogoImportado>>>();
        await salida.WriteLineAsync("Leyendo el archivo del SAT…");
        var resultado = await manejador.ManejarAsync(new ImportarCatalogos(argumentos["archivo"]), ct);

        if (resultado.Error is { } error)
        {
            await errores.WriteLineAsync(Texto(error));
            return 1;
        }

        foreach (var c in resultado.Valor)
        {
            var publicado = c.PublicadoEl is { } fecha ? $", publicado el {fecha:dd/MM/yyyy}" : "";
            await salida.WriteLineAsync(
                $"{c.Catalogo}: versión {c.Version}.{c.Revision}{publicado}; {c.Filas} filas, {c.Nuevas} nuevas, "
                + $"{c.Cambiadas} cambiadas.");
        }

        await salida.WriteLineAsync($"Listo: {resultado.Valor.Count} catálogos importados.");
        return 0;
    }

    private static string Texto(Error error) =>
        error is ErrorDeValidacion v
            ? string.Join(Environment.NewLine, v.Errores.SelectMany(par => par.Value.Select(m => $"--{par.Key}: {m}")))
            : error.Mensaje;
}
