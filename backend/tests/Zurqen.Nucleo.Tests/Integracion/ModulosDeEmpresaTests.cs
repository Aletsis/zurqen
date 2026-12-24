using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Dominio.Modulos;
using Zurqen.Nucleo.Infraestructura.Datos;
using Zurqen.Nucleo.Infraestructura.Modulos;
using Zurqen.Nucleo.Infraestructura.Tareas;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Integracion;

/// <summary>
/// RF-NUC-13 y RNF-SEG-02: los módulos de una empresa no se ven ni se cambian desde otra, y desactivar no borra. Contra
/// PostgreSQL real con el rol de la app.
/// </summary>
public sealed class ModulosDeEmpresaTests
{
    private static readonly DateTimeOffset Ahora = new(2027, 1, 4, 16, 0, 0, TimeSpan.Zero);

    private static async Task<(Guid EmpresaId, ModuloDeEmpresa Modulo)> EmpresaConComercial()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        await using var db = BaseDePruebas.Contexto(empresaId);
        var modulo = ModuloDeEmpresa.Activar("comercial", Ahora, null);
        var repositorio = new ModulosDeEmpresaRepositorioEf(db);
        await repositorio.ListarParaCambiarAsync(CancellationToken.None);
        repositorio.Agregar(modulo);
        await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(CancellationToken.None);
        return (empresaId, modulo);
    }

    [Fact]
    public async Task Una_empresa_nueva_solo_tiene_los_modulos_base()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();

        await using var db = BaseDePruebas.Contexto(empresaId);

        Assert.Empty(await new ModulosDeEmpresaRepositorioEf(db).ListarAsync(CancellationToken.None));
    }

    [Fact]
    public async Task El_repositorio_lista_solo_los_modulos_de_la_empresa_activa()
    {
        var a = await EmpresaConComercial();
        var b = await EmpresaConComercial();

        await using var db = BaseDePruebas.Contexto(a.EmpresaId);
        var modulos = await new ModulosDeEmpresaRepositorioEf(db).ListarAsync(CancellationToken.None);

        var modulo = Assert.Single(modulos);
        Assert.Equal((a.Modulo.Id, "comercial", true, Ahora), (modulo.Id, modulo.Clave, modulo.Activo, modulo.ActivadoEn));
        Assert.Equal(a.EmpresaId, modulo.EmpresaId);
        Assert.DoesNotContain(modulos, m => m.Id == b.Modulo.Id);
    }

    [Fact]
    public async Task Sin_empresa_activa_no_hay_modulos()
    {
        await EmpresaConComercial();

        await using var db = BaseDePruebas.Contexto(null);

        Assert.Equal(0, await db.ModulosDeEmpresa.CountAsync());
    }

    [Fact]
    public async Task No_se_puede_activar_un_modulo_en_otra_empresa()
    {
        var a = await EmpresaConComercial();
        var b = await BaseDePruebas.CrearEmpresa();
        var ajeno = ModuloDeEmpresa.Activar("facturacion", Ahora, null);
        ajeno.AsignarEmpresa(b);

        await using var db = BaseDePruebas.Contexto(a.EmpresaId);
        db.ModulosDeEmpresa.Add(ajeno);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    [Fact]
    public async Task No_se_pueden_cambiar_los_modulos_de_otra_empresa()
    {
        var a = await EmpresaConComercial();
        var b = await EmpresaConComercial();

        await using (var db = BaseDePruebas.Contexto(a.EmpresaId))
        {
            Assert.Equal(0, await db.ModulosDeEmpresa.Where(m => m.Id == b.Modulo.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.Activo, false)));
        }

        await using var dbB = BaseDePruebas.Contexto(b.EmpresaId);
        Assert.True((await dbB.ModulosDeEmpresa.SingleAsync(m => m.Id == b.Modulo.Id)).Activo);
    }

    [Fact]
    public async Task La_app_no_puede_borrar_modulos_ni_siquiera_los_propios()
    {
        var a = await EmpresaConComercial();

        await using var db = BaseDePruebas.Contexto(a.EmpresaId);

        var ex = await Assert.ThrowsAsync<PostgresException>(
            () => db.ModulosDeEmpresa.Where(m => m.Id == a.Modulo.Id).ExecuteDeleteAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
    }

    [Fact]
    public async Task Desactivar_y_reactivar_guarda_la_misma_fila()
    {
        var a = await EmpresaConComercial();
        var usuarioId = Guid.CreateVersion7();

        await using (var db = BaseDePruebas.Contexto(a.EmpresaId))
        {
            var repositorio = new ModulosDeEmpresaRepositorioEf(db);
            var modulo = Assert.Single(await repositorio.ListarParaCambiarAsync(CancellationToken.None));
            modulo.Desactivar(Ahora.AddDays(1), usuarioId);
            Assert.True((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(CancellationToken.None)).EsExito);
        }

        await using var leer = BaseDePruebas.Contexto(a.EmpresaId);
        var guardado = await leer.ModulosDeEmpresa.SingleAsync();
        Assert.Equal(
            (a.Modulo.Id, false, (DateTimeOffset?)Ahora.AddDays(1), (Guid?)usuarioId),
            (guardado.Id, guardado.Activo, guardado.DesactivadoEn, guardado.DesactivadoPor));
    }

    [Fact]
    public async Task Una_empresa_tiene_una_sola_fila_por_modulo()
    {
        var a = await EmpresaConComercial();

        await using var db = BaseDePruebas.Contexto(a.EmpresaId);
        var repositorio = new ModulosDeEmpresaRepositorioEf(db);
        repositorio.Agregar(ModuloDeEmpresa.Activar("comercial", Ahora, null));

        Assert.Equal(
            "El registro ya existe.",
            (await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(CancellationToken.None)).Error!.Mensaje);
    }

    [Fact]
    public async Task S3_D4_sin_empresa_activa_solo_se_saben_los_ids_de_las_que_tienen_el_modulo_activo()
    {
        var con = await EmpresaConComercial();
        var inactiva = await EmpresaConComercial();
        await using (var db = BaseDePruebas.Contexto(inactiva.EmpresaId))
        {
            (await db.ModulosDeEmpresa.SingleAsync()).Desactivar(Ahora, null);
            await db.SaveChangesAsync();
        }

        await using var sinEmpresa = BaseDePruebas.Contexto(null);
        var empresas = await new EmpresasConModuloEf(sinEmpresa).ListarAsync("comercial", CancellationToken.None);

        Assert.Contains(con.EmpresaId, empresas);
        Assert.DoesNotContain(inactiva.EmpresaId, empresas);
        Assert.Empty(await new EmpresasConModuloEf(sinEmpresa).ListarAsync("no-existe", CancellationToken.None));
        // La tabla sigue sin verse.
        Assert.Equal(0, await sinEmpresa.ModulosDeEmpresa.CountAsync());
    }

    [Fact]
    public async Task Cambiar_bloquea_la_empresa_hasta_guardar()
    {
        var a = await EmpresaConComercial();
        await using var primero = BaseDePruebas.Contexto(a.EmpresaId);
        await new ModulosDeEmpresaRepositorioEf(primero).ListarParaCambiarAsync(CancellationToken.None);

        await using var segundo = BaseDePruebas.Contexto(a.EmpresaId);
        await segundo.Database.BeginTransactionAsync();
        await segundo.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '200ms'");
        var ex = await Assert.ThrowsAsync<PostgresException>(
            () => new ModulosDeEmpresaRepositorioEf(segundo).ListarParaCambiarAsync(CancellationToken.None));
        Assert.Equal(PostgresErrorCodes.LockNotAvailable, ex.SqlState);
    }
}
