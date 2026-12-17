using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Instalacion;
using Zurqen.Nucleo.Infraestructura.Instalacion;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Integracion;

/// <summary>
/// RNF-SEG-06: nucleo.instalacion es global (sin empresa ni RLS), de una sola fila que no se borra. Contra PostgreSQL
/// real con el rol de la app. zurqen_test es una instalación dedicada, como la de todas las pruebas: ninguna prueba
/// deja otro modo guardado, porque los hosts que arrancan en paralelo dejarían de arrancar.
/// </summary>
public sealed class InstalacionTests
{
    private static readonly DateTimeOffset Ahora = DateTimeOffset.UtcNow;

    /// <summary>Asegura la fila como la dejan los hosts de las pruebas: dedicada.</summary>
    private static async Task<InstalacionGuardada> Fijada()
    {
        await using var db = BaseDePruebas.Contexto(null);
        return await new InstalacionRepositorioEf(db).FijarSiFaltaAsync(ModoDeInstalacion.Dedicada, Ahora, default);
    }

    [Fact]
    public async Task Se_lee_y_se_fija_sin_empresa_activa()
    {
        var guardada = await Fijada();

        Assert.Equal(InstalacionGuardada.IdUnico, guardada.Id);
        Assert.Equal(ModoDeInstalacion.Dedicada, guardada.Modo);
        Assert.True(guardada.FijadaEn <= DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Fijar_otra_vez_no_pisa_el_modo_guardado()
    {
        var antes = await Fijada();
        await using var db = BaseDePruebas.Contexto(null);

        var guardada = await new InstalacionRepositorioEf(db)
            .FijarSiFaltaAsync(ModoDeInstalacion.Compartida, Ahora.AddDays(1), default);

        Assert.Equal(ModoDeInstalacion.Dedicada, guardada.Modo);
        Assert.Equal(antes.FijadaEn, guardada.FijadaEn);
    }

    [Fact]
    public async Task El_modo_cambia_bloqueando_la_fila_y_se_guarda_como_texto()
    {
        await Fijada();
        await using var db = BaseDePruebas.Contexto(null);
        var repositorio = new InstalacionRepositorioEf(db);

        var instalacion = await repositorio.ObtenerParaCambiarAsync(default);
        Assert.NotNull(db.Database.CurrentTransaction);
        instalacion!.CambiarModo(ModoDeInstalacion.Compartida, Ahora);
        await db.SaveChangesAsync();
        var fila = await db.Database
            .SqlQuery<string>($"SELECT modo AS \"Value\" FROM nucleo.instalacion")
            .SingleAsync();

        // Sin confirmar: las demás pruebas siguen viendo una instalación dedicada.
        await db.Database.RollbackTransactionAsync();
        Assert.Equal("Compartida", fila);
        Assert.Equal(ModoDeInstalacion.Dedicada, (await Fijada()).Modo);
    }

    /// <summary>
    /// zurqen_app no tiene DELETE ni TRUNCATE; los triggers de la migración detienen también al rol dueño.
    /// </summary>
    [Theory]
    [InlineData("DELETE FROM nucleo.instalacion")]
    [InlineData("TRUNCATE nucleo.instalacion")]
    public async Task La_app_no_puede_borrarla_ni_vaciar_la_tabla(string sql)
    {
        await Fijada();
        await using var db = BaseDePruebas.Contexto(null);

        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql));

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
        Assert.Equal(ModoDeInstalacion.Dedicada, (await Fijada()).Modo);
    }

    [Theory]
    [InlineData(2, "Dedicada", "ck_instalacion_una_sola_fila")]
    [InlineData(1, "Local", "ck_instalacion_modo")]
    public async Task Solo_admite_una_fila_con_un_modo_valido(short id, string modo, string restriccion)
    {
        await using var db = BaseDePruebas.Contexto(null);

        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO nucleo.instalacion (id, modo, fijada_en) VALUES ({id}, {modo}, now())
            ON CONFLICT (id) DO NOTHING
            """));

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal(restriccion, error.ConstraintName);
    }
}
