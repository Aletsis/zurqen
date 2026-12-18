using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Fiscal.Dominio.Catalogos;
using Zurqen.Fiscal.Infraestructura.Catalogos;
using static Zurqen.Fiscal.Tests.Soporte.BaseDePruebas;

namespace Zurqen.Fiscal.Tests.Integracion;

/// <summary>
/// RF-FIS-01 y S2 D3 contra PostgreSQL: la importación escribe con zurqen_catalogos, sin borrar, y la aplicación solo
/// lee.
/// </summary>
public sealed class CatalogosEnPostgresTests
{
    [Fact]
    public async Task Lo_guardado_se_lee_con_sus_atributos_y_queda_el_registro_de_la_importacion()
    {
        var marca = Marca();
        await Guardar(CatalogoSat.RegimenFiscal, Leida(marca, "Régimen de prueba",
            atributos: new Dictionary<string, string> { ["fisica"] = "true", ["moral"] = "false" }));

        await using var db = ContextoDeLaApp();
        var clave = await db.Claves.SingleAsync(c => c.Clave == marca);
        Assert.Equal(("Régimen de prueba", CatalogoSat.RegimenFiscal, Ahora),
            (clave.Descripcion, clave.Catalogo, clave.ActualizadaEn));
        Assert.Equal(new Dictionary<string, string> { ["fisica"] = "true", ["moral"] = "false" }, clave.Atributos);
        var importacion = await db.Importaciones.SingleAsync(i => i.Archivo == $"{marca}.xls");
        Assert.Equal((CatalogoSat.RegimenFiscal, "1", "0", new DateOnly(2026, 12, 4), 1, 1, 0),
            (importacion.Catalogo, importacion.Version, importacion.Revision, importacion.PublicadoEl, importacion.Filas,
                importacion.Nuevas, importacion.Cambiadas));
    }

    [Fact]
    public async Task Una_segunda_importacion_actualiza_sin_duplicar()
    {
        var marca = Marca();
        await Guardar(CatalogoSat.ClaveUnidad, Leida(marca, "Unidad"));

        await using (var almacen = new AlmacenDeCatalogosEf(new ConexionDeCatalogos(Catalogos)))
        {
            var guardada = (await almacen.ClavesAsync(CatalogoSat.ClaveUnidad, default)).Single(c => c.Clave == marca);
            Assert.True(guardada.Actualizar(Leida(marca, "Unidad renombrada"), Ahora.AddDays(1)));
            await almacen.GuardarAsync([], ImportacionDeCatalogo.Registrar(
                Catalogo(CatalogoSat.ClaveUnidad, Leida(marca, "Unidad renombrada")), "prueba.xls", 0, 1), default);
        }

        await using var db = ContextoDeLaApp();
        var claves = await db.Claves.Where(c => c.Clave == marca).ToListAsync();
        Assert.Equal("Unidad renombrada", Assert.Single(claves).Descripcion);
    }

    [Fact]
    public async Task La_identidad_no_se_repite_dentro_de_un_catalogo()
    {
        var marca = Marca();
        await Guardar(CatalogoSat.Moneda, Leida(marca, "Una"));

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => Guardar(CatalogoSat.Moneda, Leida(marca, "Otra")));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
        // La misma clave en otro catálogo sí se puede.
        await Guardar(CatalogoSat.FormaPago, Leida(marca, "Otra"));
    }

    [Fact]
    public async Task Sin_la_cadena_de_zurqen_catalogos_explica_que_falta_y_cerrar_sin_usarlo_no_falla()
    {
        await using var almacen = new AlmacenDeCatalogosEf(new ConexionDeCatalogos(" "));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => almacen.ClavesAsync(CatalogoSat.Moneda, default));

        Assert.StartsWith("Falta ConnectionStrings:CatalogosSat, la conexión con el rol zurqen_catalogos", error.Message);
    }

    public static TheoryData<string> EscriturasDeLaApp =>
    [
        "INSERT INTO fiscal.claves_de_catalogo (id, catalogo, identidad, clave, descripcion, busqueda, vigente_desde, atributos, actualizada_en, creado_en) VALUES (gen_random_uuid(), 'Moneda', 'x', 'x', 'x', 'x', now(), '{}', now(), now())",
        "UPDATE fiscal.claves_de_catalogo SET descripcion = 'x' WHERE false",
        "DELETE FROM fiscal.claves_de_catalogo WHERE false",
        "INSERT INTO fiscal.importaciones_de_catalogo (id, catalogo, version, revision, archivo, filas, nuevas, cambiadas, creado_en) VALUES (gen_random_uuid(), 'Moneda', '1', '0', 'x', 0, 0, 0, now())",
        "TRUNCATE fiscal.claves_de_catalogo",
    ];

    [Theory]
    [MemberData(nameof(EscriturasDeLaApp))]
    public async Task La_aplicacion_no_puede_escribir_en_fiscal(string sql)
    {
        var error = await Assert.ThrowsAsync<PostgresException>(() => Ejecutar(App, sql));

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }

    public static TheoryData<string> BorradosDeLaImportacion =>
    [
        "DELETE FROM fiscal.claves_de_catalogo WHERE false",
        "UPDATE fiscal.importaciones_de_catalogo SET archivo = 'x' WHERE false",
        "DELETE FROM fiscal.importaciones_de_catalogo WHERE false",
        "TRUNCATE fiscal.claves_de_catalogo",
    ];

    [Theory]
    [MemberData(nameof(BorradosDeLaImportacion))]
    public async Task La_importacion_no_borra_claves_ni_cambia_su_registro(string sql)
    {
        var error = await Assert.ThrowsAsync<PostgresException>(() => Ejecutar(Catalogos, sql));

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }

    private static async Task Ejecutar(string cadena, string sql)
    {
        await using var conexion = new NpgsqlConnection(cadena);
        await conexion.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, conexion);
        await comando.ExecuteNonQueryAsync();
    }
}
