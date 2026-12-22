using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Fiscal.Aplicacion.Catalogos;
using Zurqen.Fiscal.Dominio.Catalogos;
using Zurqen.Fiscal.Infraestructura.Catalogos;
using static Zurqen.Fiscal.Tests.Soporte.BaseDePruebas;

namespace Zurqen.Fiscal.Tests.Integracion;

/// <summary>RF-FIS-01 y S2 D2 contra PostgreSQL: la búsqueda y la vigencia se resuelven en la base, con zurqen_app.</summary>
/// <remarks>
/// Se listan por id (UUID v7), y dentro del mismo milisegundo el orden no es el del archivo: por eso las pruebas comparan
/// los resultados ordenados.
/// </remarks>
public sealed class ConsultaDeCatalogosEnPostgresTests
{
    private static async Task<List<string>> Buscar(CatalogoSat catalogo, string buscar, DateOnly? vigentesAl = null)
    {
        await using var db = ContextoDeLaApp();
        var pagina = SolicitudDePagina.Crear(null, null).Valor;
        var leidas = await new ConsultaDeCatalogosEf(db)
            .ListarAsync(catalogo, TextoDeBusqueda.Palabras(buscar), vigentesAl, pagina, default);
        return leidas.Select(c => c.Clave).ToList();
    }

    [Fact]
    public async Task Busca_cada_palabra_sin_acentos_en_clave_descripcion_y_texto_extra()
    {
        var marca = Marca();
        await Guardar(CatalogoSat.ClaveProdServ,
            Leida($"{marca}1", "Servicio de crédito"),
            Leida($"{marca}2", "Servicios de transporte") with
            {
                Busqueda = TextoDeBusqueda.Normalizar($"{marca}2 Servicios de transporte fletes"),
            },
            Leida($"{marca}3", "Mercancía"));

        Assert.Equal([$"{marca}1", $"{marca}2"], (await Buscar(CatalogoSat.ClaveProdServ, $"{marca} SERVICIO")).Order());
        Assert.Equal([$"{marca}1"], await Buscar(CatalogoSat.ClaveProdServ, $"credito {marca}"));
        Assert.Equal([$"{marca}2"], await Buscar(CatalogoSat.ClaveProdServ, $"{marca} fletes"));
        Assert.Equal([$"{marca}3"], await Buscar(CatalogoSat.ClaveProdServ, $"{marca}3"));
        Assert.Empty(await Buscar(CatalogoSat.ClaveUnidad, marca));
    }

    [Theory]
    [InlineData("%")]
    [InlineData(@"\")]
    public async Task Los_comodines_se_buscan_como_texto(string comodin)
    {
        var marca = Marca();
        await Guardar(CatalogoSat.ClaveProdServ, Leida($"{marca}a", "Sin comodines"), Leida($"{marca}b", $"Con {comodin} literal"));

        Assert.Equal([$"{marca}b"], await Buscar(CatalogoSat.ClaveProdServ, $"{marca} {comodin}"));
    }

    [Fact]
    public async Task Filtra_por_vigencia()
    {
        var marca = Marca();
        await Guardar(CatalogoSat.CodigoPostal,
            Leida($"{marca}1", "Vieja", new DateOnly(2020, 1, 1), new DateOnly(2021, 12, 31)),
            Leida($"{marca}2", "Vigente", new DateOnly(2022, 1, 1)),
            Leida($"{marca}3", "Futura", new DateOnly(2030, 1, 1)));
        await Guardar(CatalogoSat.CodigoPostal, Leida($"{marca}4", "Otra vigente", new DateOnly(2022, 1, 1)));

        Assert.Equal([$"{marca}2", $"{marca}4"], (await Buscar(CatalogoSat.CodigoPostal, marca, new DateOnly(2026, 12, 17))).Order());
        Assert.Equal([$"{marca}1"], await Buscar(CatalogoSat.CodigoPostal, marca, new DateOnly(2021, 12, 31)));
        Assert.Equal([$"{marca}1", $"{marca}2", $"{marca}3", $"{marca}4"], (await Buscar(CatalogoSat.CodigoPostal, marca)).Order());
    }

    [Fact]
    public async Task Sugiere_primero_la_clave_exacta_despues_lo_que_empieza_asi_y_lo_mas_corto()
    {
        var marca = Marca();
        await Guardar(CatalogoSat.ClaveUnidad,
            Leida($"{marca}1", $"Decímetro {marca}"),
            Leida($"{marca}2", $"{marca} cúbico por hora"),
            Leida($"{marca}3", $"{marca} cúbico"),
            Leida($"{marca}4", $"Un {marca}"),
            Leida($"{marca}5", $"{marca} vencido", hasta: new DateOnly(2023, 1, 1)),
            Leida(marca.ToUpperInvariant(), "Una descripción mucho más larga que todas las demás"));
        await Guardar(CatalogoSat.ClaveProdServ, Leida($"{marca}6", marca));

        async Task<string[]> Sugerir(string texto, int maximo = 20)
        {
            await using var db = ContextoDeLaApp();
            var claves = await new ConsultaDeCatalogosEf(db)
                .SugerirAsync(CatalogoSat.ClaveUnidad, texto, new DateOnly(2026, 12, 22), maximo, default);
            return [.. claves.Select(c => c.Clave)];
        }

        Assert.Equal(
            [marca.ToUpperInvariant(), $"{marca}3", $"{marca}2", $"{marca}4", $"{marca}1"], await Sugerir(marca));
        Assert.Equal([marca.ToUpperInvariant(), $"{marca}3"], await Sugerir(marca, 2));
        Assert.Equal([$"{marca}2"], await Sugerir($"hora {marca}"));
    }

    [Fact]
    public async Task Los_demas_modulos_consultan_la_clave_vigente_por_ICatalogosSat()
    {
        var marca = Marca();
        await Guardar(CatalogoSat.RegimenFiscal, Leida(marca, "Régimen", new DateOnly(2022, 1, 1), new DateOnly(2026, 12, 31)));
        await using var db = ContextoDeLaApp();
        var catalogos = new CatalogosSat(new ConsultaDeCatalogosEf(db));

        var primerDia = await catalogos.ObtenerVigenteAsync(CatalogoSat.RegimenFiscal, marca, new DateOnly(2022, 1, 1), default);
        var antes = await catalogos.ObtenerVigenteAsync(CatalogoSat.RegimenFiscal, marca, new DateOnly(2021, 12, 31), default);
        var vigente = await catalogos.ObtenerVigenteAsync(CatalogoSat.RegimenFiscal, marca, new DateOnly(2026, 12, 31), default);
        var vencida = await catalogos.ObtenerVigenteAsync(CatalogoSat.RegimenFiscal, marca, new DateOnly(2027, 1, 1), default);
        var otroCatalogo = await catalogos.ObtenerVigenteAsync(CatalogoSat.UsoCfdi, marca, new DateOnly(2026, 1, 1), default);

        Assert.Equal("Régimen", primerDia!.Descripcion);
        Assert.Null(antes);
        Assert.Equal("Régimen", vigente!.Descripcion);
        Assert.Null(vencida);
        Assert.Null(otroCatalogo);
    }
}
