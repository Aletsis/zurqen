using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Dominio.Catalogos;

namespace Zurqen.Fiscal.Aplicacion.Catalogos;

/// <summary>Lee las hojas de un libro de Excel.</summary>
public interface ILibroDeCatalogos
{
    /// <summary>
    /// Las hojas para las que <paramref name="incluir"/> dice que sí, o un error de validación si el archivo no existe o
    /// no es un libro de Excel.
    /// </summary>
    Task<Resultado<IReadOnlyList<HojaDeCalculo>>> LeerAsync(string ruta, Func<string, bool> incluir, CancellationToken ct);
}

/// <summary>
/// Escritura de los catálogos. Usa su propia conexión con el rol <c>zurqen_catalogos</c>: <c>zurqen_app</c> solo puede
/// leer el esquema <c>fiscal</c> (S2, D3).
/// </summary>
public interface IAlmacenDeCatalogos
{
    /// <summary>Las filas guardadas del catálogo, listas para actualizarse.</summary>
    Task<IReadOnlyList<ClaveDeCatalogo>> ClavesAsync(CatalogoSat catalogo, CancellationToken ct);

    /// <summary>
    /// Guarda en una transacción las filas nuevas, los cambios a las que regresó <see cref="ClavesAsync"/> y el registro
    /// de la importación.
    /// </summary>
    Task GuardarAsync(IReadOnlyList<ClaveDeCatalogo> nuevas, ImportacionDeCatalogo importacion, CancellationToken ct);
}

/// <param name="Archivo">Ruta del <c>catCFDI.xls</c> del SAT.</param>
public sealed record ImportarCatalogos(string? Archivo);

/// <summary>Lo que cambió en un catálogo.</summary>
public sealed record CatalogoImportado(
    CatalogoSat Catalogo,
    string Version,
    string Revision,
    DateOnly? PublicadoEl,
    int Filas,
    int Nuevas,
    int Cambiadas);

/// <summary>
/// RF-FIS-01: importa los catálogos del SAT que usa la V1. Es idempotente: una fila que no cambió no se toca, así que
/// volver a importar el mismo archivo no duplica nada. Cada catálogo se guarda en su propia transacción; si algo falla a
/// la mitad, basta con volver a correrlo.
/// </summary>
public sealed class ImportarCatalogosManejador(
    ILibroDeCatalogos libro,
    IAlmacenDeCatalogos almacen,
    TimeProvider reloj)
    : IManejador<ImportarCatalogos, IReadOnlyList<CatalogoImportado>>
{
    public async Task<Resultado<IReadOnlyList<CatalogoImportado>>> ManejarAsync(
        ImportarCatalogos comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.Archivo))
        {
            return ErrorDeValidacion.EnCampo("archivo", "Indica la ruta del catCFDI.xls del SAT.");
        }

        var hojas = await libro.LeerAsync(comando.Archivo, InterpreteDeCatalogos.EsHojaDeInteres, ct);
        if (hojas.Error is { } errorDeLectura)
        {
            return errorDeLectura;
        }

        var catalogos = InterpreteDeCatalogos.Interpretar(hojas.Valor);
        if (catalogos.Error is { } errorDeFormato)
        {
            return errorDeFormato;
        }

        var archivo = Path.GetFileName(comando.Archivo);
        var importados = new List<CatalogoImportado>();
        foreach (var leido in catalogos.Valor)
        {
            importados.Add(await ImportarAsync(leido, archivo, ct));
        }

        return importados;
    }

    private async Task<CatalogoImportado> ImportarAsync(CatalogoLeido leido, string archivo, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        var guardadas = (await almacen.ClavesAsync(leido.Catalogo, ct)).ToDictionary(c => c.Identidad, StringComparer.Ordinal);
        var nuevas = new List<ClaveDeCatalogo>();
        var cambiadas = 0;
        foreach (var clave in leido.Claves)
        {
            if (guardadas.TryGetValue(clave.Identidad, out var guardada))
            {
                cambiadas += guardada.Actualizar(clave, ahora) ? 1 : 0;
            }
            else
            {
                nuevas.Add(ClaveDeCatalogo.Crear(leido.Catalogo, clave, ahora));
            }
        }

        var importacion = ImportacionDeCatalogo.Registrar(leido, archivo, nuevas.Count, cambiadas);
        await almacen.GuardarAsync(nuevas, importacion, ct);
        return new CatalogoImportado(
            leido.Catalogo,
            importacion.Version,
            importacion.Revision,
            importacion.PublicadoEl,
            importacion.Filas,
            importacion.Nuevas,
            importacion.Cambiadas);
    }
}
