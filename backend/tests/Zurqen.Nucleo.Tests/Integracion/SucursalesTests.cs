using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Dominio.Sucursales;
using Zurqen.Nucleo.Infraestructura.Datos;
using Zurqen.Nucleo.Infraestructura.Sucursales;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Integracion;

/// <summary>
/// RF-NUC-14 y RNF-SEG-02: las sucursales de una empresa no se ven ni se cambian desde otra. Contra PostgreSQL real con
/// el rol de la app.
/// </summary>
public sealed class SucursalesTests
{
    private static async Task<(Guid EmpresaId, Sucursal Norte)> EmpresaConNorte()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        var norte = Crear.Sucursal();
        await using var db = BaseDePruebas.Contexto(empresaId);
        new SucursalesRepositorioEf(db).Agregar(norte);
        Assert.True((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default)).EsExito);
        return (empresaId, norte);
    }

    private static async Task<IReadOnlyList<string>> Claves(Guid? empresaId)
    {
        await using var db = BaseDePruebas.Contexto(empresaId);
        var todas = await new SucursalesRepositorioEf(db).ListarAsync(SolicitudDePagina.Crear(null, null).Valor, default);
        return [.. todas.Select(s => s.Clave).Order()];
    }

    [Fact]
    public async Task Cada_empresa_lista_solo_sus_sucursales_y_dos_pueden_usar_la_misma_clave()
    {
        var a = await EmpresaConNorte();
        var b = await EmpresaConNorte();

        await using var db = BaseDePruebas.Contexto(a.EmpresaId);
        var repositorio = new SucursalesRepositorioEf(db);

        Assert.Equal(["MATRIZ", "NORTE"], await Claves(a.EmpresaId));
        Assert.Equal(a.EmpresaId, (await repositorio.ObtenerAsync(a.Norte.Id, default))!.EmpresaId);
        Assert.Null(await repositorio.ObtenerAsync(b.Norte.Id, default));
        Assert.Null(await repositorio.ObtenerParaCambiarAsync(b.Norte.Id, default));
        Assert.Empty(await Claves(null));
    }

    [Fact]
    public async Task No_se_puede_crear_una_sucursal_en_otra_empresa()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var ajena = Crear.Sucursal();
        ajena.AsignarEmpresa(await BaseDePruebas.CrearEmpresa());

        await using var db = BaseDePruebas.Contexto(a);
        db.Sucursales.Add(ajena);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    [Fact]
    public async Task No_se_pueden_cambiar_las_sucursales_de_otra_empresa_ni_borrar_las_propias()
    {
        var a = await EmpresaConNorte();
        var b = await EmpresaConNorte();

        await using var db = BaseDePruebas.Contexto(a.EmpresaId);

        Assert.Equal(0, await db.Sucursales.Where(s => s.Id == b.Norte.Id)
            .ExecuteUpdateAsync(c => c.SetProperty(s => s.Activa, false)));
        var ex = await Assert.ThrowsAsync<PostgresException>(
            () => db.Sucursales.Where(s => s.Id == a.Norte.Id).ExecuteDeleteAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
    }

    [Fact]
    public async Task La_edicion_y_el_estado_se_guardan()
    {
        var a = await EmpresaConNorte();
        await using (var db = BaseDePruebas.Contexto(a.EmpresaId))
        {
            var norte = (await new SucursalesRepositorioEf(db).ObtenerParaCambiarAsync(a.Norte.Id, default))!;
            Assert.True(norte.Editar(Crear.DatosDeSucursal("CENTRO", "Centro", "06600")));
            Assert.True(norte.Desactivar(hayOtraActiva: true).EsExito);
            Assert.True((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default)).EsExito);
        }

        await using var lectura = BaseDePruebas.Contexto(a.EmpresaId);
        var guardada = (await new SucursalesRepositorioEf(lectura).ObtenerAsync(a.Norte.Id, default))!;
        Assert.Equal(
            ("CENTRO", "Centro", "06600", false),
            (guardada.Clave, guardada.Nombre, guardada.CodigoPostal, guardada.Activa));
        Assert.Equal(Crear.Direccion("06600"), guardada.Direccion);
    }

    [Fact]
    public async Task La_Matriz_nace_sin_direccion_y_la_base_no_admite_una_a_medias()
    {
        await using var db = BaseDePruebas.Contexto(await BaseDePruebas.CrearEmpresa());
        var matriz = await BaseDePruebas.Matriz(db);

        Assert.Null(matriz.Direccion);
        FormattableString[] aMedias =
        [
            $"UPDATE nucleo.sucursales SET direccion_calle = 'x' WHERE id = {matriz.Id}",
            $"UPDATE nucleo.sucursales SET direccion_numero_interior = 'x' WHERE id = {matriz.Id}",
        ];
        foreach (var sql in aMedias)
        {
            var ex = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(sql));
            Assert.Equal("ck_sucursales_direccion_completa", ex.ConstraintName);
        }
    }

    [Fact]
    public async Task La_clave_es_unica_en_la_empresa_y_puede_excluir_a_la_propia_sucursal()
    {
        var a = await EmpresaConNorte();
        await using var db = BaseDePruebas.Contexto(a.EmpresaId);
        var repositorio = new SucursalesRepositorioEf(db);

        Assert.True(await repositorio.ExisteClaveAsync("NORTE", null, default));
        Assert.False(await repositorio.ExisteClaveAsync("NORTE", a.Norte.Id, default));
        Assert.True(await repositorio.ExisteClaveAsync("MATRIZ", a.Norte.Id, default));
        Assert.False(await repositorio.ExisteClaveAsync("SUR", null, default));

        repositorio.Agregar(Crear.Sucursal());
        Assert.IsType<ErrorDeConflicto>((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default)).Error);
    }

    [Fact]
    public async Task Hay_otra_activa_no_cuenta_a_la_propia_ni_a_las_desactivadas()
    {
        var a = await EmpresaConNorte();
        await using var db = BaseDePruebas.Contexto(a.EmpresaId);
        var repositorio = new SucursalesRepositorioEf(db);
        var matrizId = await db.Sucursales.Where(s => s.Clave == "MATRIZ").Select(s => s.Id).SingleAsync();

        Assert.True(await repositorio.HayOtraActivaAsync(matrizId, default));
        (await repositorio.ObtenerParaCambiarAsync(a.Norte.Id, default))!.Desactivar(hayOtraActiva: true);
        await db.SaveChangesAsync();

        Assert.False(await repositorio.HayOtraActivaAsync(matrizId, default));
        Assert.True(await repositorio.HayOtraActivaAsync(a.Norte.Id, default));
    }

    [Fact]
    public async Task Dos_cambios_de_estado_simultaneos_se_esperan()
    {
        var a = await EmpresaConNorte();
        await using var primero = BaseDePruebas.Contexto(a.EmpresaId);
        await new SucursalesRepositorioEf(primero).BloquearEstadosAsync(default);

        await using var segundo = BaseDePruebas.Contexto(a.EmpresaId);
        await segundo.Database.BeginTransactionAsync();
        await segundo.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '200ms'");
        var ex = await Assert.ThrowsAsync<PostgresException>(
            () => new SucursalesRepositorioEf(segundo).BloquearEstadosAsync(default));
        Assert.Equal(PostgresErrorCodes.LockNotAvailable, ex.SqlState);
    }

    [Fact]
    public async Task Lista_las_activas_de_su_empresa_en_orden_de_alta()
    {
        var a = await EmpresaConNorte();
        await EmpresaConNorte();
        await using (var cambio = BaseDePruebas.Contexto(a.EmpresaId))
        {
            var cerrada = Crear.Sucursal("SUR", "Sucursal Sur");
            cerrada.Desactivar(hayOtraActiva: true);
            cambio.Sucursales.Add(cerrada);
            await cambio.SaveChangesAsync();
        }

        await using var db = BaseDePruebas.Contexto(a.EmpresaId);
        var activas = await new SucursalesRepositorioEf(db).ListarActivasAsync(default);

        Assert.Equal(["MATRIZ", "NORTE"], activas.Select(s => s.Clave));
    }
}
