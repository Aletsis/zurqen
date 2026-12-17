using Zurqen.Compartido.Dominio;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;
using Zurqen.Nucleo.Infraestructura.Permisos;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Integracion;

/// <summary>
/// RF-NUC-03 y RNF-SEG-02: los ajustes de permisos de una empresa no se ven ni se cambian desde otra. Contra
/// PostgreSQL real con el rol de la app.
/// </summary>
public sealed class PermisosDeFuncionTests
{
    private static async Task<(Guid EmpresaId, Guid VentasId, AjusteDePermiso Ajuste)> EmpresaConAjuste()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        await using var db = BaseDePruebas.Contexto(empresaId);
        var ventas = await db.Funciones.SingleAsync(f => f.Plantilla == Plantilla.Ventas);
        var ajuste = AjusteDePermiso.Crear(ventas.Id, PermisosDelNucleo.VerFacturas, true);
        new AjustesDePermisoRepositorioEf(db).Agregar(ajuste);
        await db.SaveChangesAsync();
        return (empresaId, ventas.Id, ajuste);
    }

    [Fact]
    public async Task El_repositorio_lista_solo_los_ajustes_de_la_empresa_activa()
    {
        var a = await EmpresaConAjuste();
        var b = await EmpresaConAjuste();

        await using var db = BaseDePruebas.Contexto(a.EmpresaId);
        var ajustes = await new AjustesDePermisoRepositorioEf(db).ListarAsync(CancellationToken.None);

        var ajuste = Assert.Single(ajustes);
        Assert.Equal(a.Ajuste.Id, ajuste.Id);
        Assert.Equal((a.VentasId, "VerFacturas", true), (ajuste.FuncionId, ajuste.Permiso, ajuste.Concedido));
        Assert.Equal(a.EmpresaId, ajuste.EmpresaId);
        Assert.DoesNotContain(ajustes, x => x.Id == b.Ajuste.Id);
    }

    [Fact]
    public async Task Sin_empresa_activa_no_hay_ajustes()
    {
        await EmpresaConAjuste();

        await using var db = BaseDePruebas.Contexto(null);

        Assert.Equal(0, await db.PermisosDeFuncion.CountAsync());
    }

    [Fact]
    public async Task No_se_puede_insertar_un_ajuste_en_otra_empresa()
    {
        var a = await EmpresaConAjuste();
        var b = await EmpresaConAjuste();
        var ajeno = AjusteDePermiso.Crear(b.VentasId, PermisosDelNucleo.Timbrar, true);
        ajeno.AsignarEmpresa(b.EmpresaId);

        await using var db = BaseDePruebas.Contexto(a.EmpresaId);
        db.PermisosDeFuncion.Add(ajeno);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    [Fact]
    public async Task No_se_puede_ajustar_una_funcion_de_otra_empresa_aunque_se_conozca_su_id()
    {
        var a = await EmpresaConAjuste();
        var b = await EmpresaConAjuste();

        await using var db = BaseDePruebas.Contexto(a.EmpresaId);
        db.PermisosDeFuncion.Add(AjusteDePermiso.Crear(b.VentasId, PermisosDelNucleo.Timbrar, true));

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    [Fact]
    public async Task No_se_pueden_cambiar_ni_borrar_los_ajustes_de_otra_empresa()
    {
        var a = await EmpresaConAjuste();
        var b = await EmpresaConAjuste();

        await using (var db = BaseDePruebas.Contexto(a.EmpresaId))
        {
            Assert.Equal(0, await db.PermisosDeFuncion.Where(x => x.Id == b.Ajuste.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Concedido, false)));
            Assert.Equal(0, await db.PermisosDeFuncion.Where(x => x.Id == b.Ajuste.Id).ExecuteDeleteAsync());
        }

        await using var dbB = BaseDePruebas.Contexto(b.EmpresaId);
        Assert.True((await dbB.PermisosDeFuncion.SingleAsync(x => x.Id == b.Ajuste.Id)).Concedido);
    }

    [Fact]
    public async Task Una_funcion_tiene_un_solo_ajuste_por_permiso_y_se_quita_con_el_repositorio()
    {
        var a = await EmpresaConAjuste();

        await using (var db = BaseDePruebas.Contexto(a.EmpresaId))
        {
            db.PermisosDeFuncion.Add(AjusteDePermiso.Crear(a.VentasId, PermisosDelNucleo.VerFacturas, false));
            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
        }

        await using (var db = BaseDePruebas.Contexto(a.EmpresaId))
        {
            var repositorio = new AjustesDePermisoRepositorioEf(db);
            repositorio.Quitar(Assert.Single(await repositorio.ListarAsync(CancellationToken.None)));
            await db.SaveChangesAsync();
        }

        await using var leer = BaseDePruebas.Contexto(a.EmpresaId);
        Assert.False(await leer.PermisosDeFuncion.AnyAsync());
    }
}
