using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Fiscal.Dominio.Catalogos;
using Zurqen.Fiscal.Infraestructura.Catalogos;
using Zurqen.Fiscal.Infraestructura.Datos;

namespace Zurqen.Fiscal.Tests.Soporte;

/// <summary>
/// zurqen_test con los roles de cada uso: zurqen_app (solo lee el esquema fiscal) y zurqen_catalogos (la importación).
/// Nunca zurqen_owner: ocultaría un permiso de más.
/// </summary>
internal static class BaseDePruebas
{
    public static readonly string App =
        Environment.GetEnvironmentVariable("ZURQEN_TEST_CS")
        ?? "Host=localhost;Database=zurqen_test;Username=zurqen_app;Password=zurqen_app_dev";

    public static readonly string Catalogos =
        Environment.GetEnvironmentVariable("ZURQEN_CATALOGOS_TEST_CS")
        ?? "Host=localhost;Database=zurqen_test;Username=zurqen_catalogos;Password=zurqen_catalogos_dev";

    public static FiscalDbContext ContextoDeLaApp() => new(FiscalDbContext.Opciones(App));

    /// <summary>
    /// Los catálogos son globales y las pruebas corren en paralelo: cada prueba usa claves con su propia marca, que
    /// también sirve para buscarlas.
    /// </summary>
    public static string Marca() => "zz" + Guid.NewGuid().ToString("N")[..10];

    public static ClaveLeida Leida(
        string clave,
        string descripcion,
        DateOnly? desde = null,
        DateOnly? hasta = null,
        IReadOnlyDictionary<string, string>? atributos = null,
        string? identidad = null) =>
        new(
            identidad ?? clave,
            clave,
            descripcion,
            TextoDeBusqueda.Normalizar($"{clave} {descripcion}"),
            desde ?? new DateOnly(2022, 1, 1),
            hasta,
            atributos ?? new Dictionary<string, string>());

    public static CatalogoLeido Catalogo(CatalogoSat catalogo, params ClaveLeida[] claves) =>
        new(catalogo, new VersionDelSat("1", "0", new DateOnly(2026, 12, 4), new DateOnly(2022, 1, 1)), claves);

    public static readonly DateTimeOffset Ahora = new(2026, 12, 17, 18, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Guarda las claves como una importación, con el rol zurqen_catalogos. El archivo se llama como la primera clave:
    /// la tabla es global, y así cada prueba encuentra su propio registro.
    /// </summary>
    public static async Task<string> Guardar(CatalogoSat catalogo, params ClaveLeida[] claves)
    {
        await using var almacen = new AlmacenDeCatalogosEf(new ConexionDeCatalogos(Catalogos));
        var leido = Catalogo(catalogo, claves);
        await almacen.GuardarAsync(
            claves.Select(c => ClaveDeCatalogo.Crear(catalogo, c, Ahora)).ToList(),
            ImportacionDeCatalogo.Registrar(leido, $"{claves[0].Clave}.xls", claves.Length, 0),
            default);
        return claves[0].Clave;
    }
}
