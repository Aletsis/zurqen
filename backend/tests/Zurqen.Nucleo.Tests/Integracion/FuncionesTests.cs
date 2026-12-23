using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;
using Zurqen.Nucleo.Infraestructura.Funciones;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Integracion;

/// <summary>
/// RF-NUC-03 y RNF-SEG-02: <c>nucleo.funciones</c> y <c>nucleo.funciones_de_membresia</c> aisladas por empresa, contra
/// PostgreSQL real con el rol de la app.
/// </summary>
public sealed class FuncionesTests
{
    [Fact]
    public async Task Cada_empresa_ve_solo_sus_funciones_y_las_de_sus_membresias()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var b = await BaseDePruebas.CrearEmpresa();
        await BaseDePruebas.CrearPersona(a, Plantilla.Direccion);
        await BaseDePruebas.CrearPersona(b, Plantilla.Ventas);

        await using var db = BaseDePruebas.Contexto(a);
        var funciones = await db.Funciones.ToListAsync();
        var asignadas = await db.FuncionesDeMembresia.ToListAsync();

        Assert.Equal(3, funciones.Count);
        Assert.All(funciones, f => Assert.Equal(a, f.EmpresaId));
        var asignada = Assert.Single(asignadas);
        Assert.Equal(a, asignada.EmpresaId);
        Assert.Equal(funciones.Single(f => f.EsDireccion).Id, asignada.FuncionId);
    }

    [Fact]
    public async Task Sin_empresa_no_se_ve_ninguna()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();
        var persona = await BaseDePruebas.CrearPersona(empresa);

        await using var db = BaseDePruebas.Contexto(null, persona.Id);

        Assert.False(await db.Funciones.AnyAsync());
        Assert.False(await db.FuncionesDeMembresia.AnyAsync());
        // La membresía propia sí se ve (para elegir empresa), pero sin las funciones de esa empresa.
        Assert.Empty((await db.Membresias.SingleAsync()).FuncionIds);
    }

    [Fact]
    public async Task RF_NUC_03_eliminar_una_funcion_se_lleva_sus_ajustes_y_cuenta_tambien_a_las_personas_desactivadas()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();
        await BaseDePruebas.CrearPersona(empresa, Plantilla.Ventas);
        await using (var previo = BaseDePruebas.Contexto(empresa))
        {
            (await previo.Membresias.SingleAsync()).Desactivar();
            var administracion = await previo.Funciones.SingleAsync(f => f.Plantilla == Plantilla.Administracion);
            previo.PermisosDeFuncion.Add(
                AjusteDePermiso.Crear(administracion.Id, PermisosDelNucleo.ConfigurarEmpresa, true));
            await previo.SaveChangesAsync();
        }

        await using var db = BaseDePruebas.Contexto(empresa);
        var repositorio = new FuncionesRepositorioEf(db);
        var funciones = await repositorio.ListarParaCambiarAsync(default);
        var sinPersonas = funciones.Single(f => f.Plantilla == Plantilla.Administracion);

        Assert.Equal(1, await repositorio.ContarPersonasAsync(funciones.Single(f => f.Plantilla == Plantilla.Ventas).Id, default));
        Assert.Equal(0, await repositorio.ContarPersonasAsync(sinPersonas.Id, default));
        repositorio.Quitar(sinPersonas);
        Assert.True((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default)).EsExito);

        await using var otra = BaseDePruebas.Contexto(empresa);
        Assert.Equal(["Dirección", "Ventas"], await otra.Funciones.Select(f => f.Nombre).OrderBy(n => n).ToListAsync());
        Assert.False(await otra.PermisosDeFuncion.AnyAsync());
    }

    [Fact]
    public async Task Mientras_se_elimina_nadie_recibe_la_funcion_ni_se_cambia_otra()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();
        await using var primero = BaseDePruebas.Contexto(empresa);
        var repositorio = new FuncionesRepositorioEf(primero);
        var ventas = (await repositorio.ListarParaCambiarAsync(default)).Single(f => f.Plantilla == Plantilla.Ventas);
        await repositorio.ContarPersonasAsync(ventas.Id, default);

        await using var segundo = BaseDePruebas.Contexto(empresa);
        await segundo.Transaccion.IniciarAsync(default);
        await segundo.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '200ms'");
        var ex = await Assert.ThrowsAsync<PostgresException>(() => segundo.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM nucleo.funciones WHERE id = {ventas.Id} FOR KEY SHARE"));
        Assert.Equal(PostgresErrorCodes.LockNotAvailable, ex.SqlState);

        await using var tercero = BaseDePruebas.Contexto(empresa);
        await tercero.Transaccion.IniciarAsync(default);
        await tercero.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '200ms'");
        var otraFuncion = await Assert.ThrowsAsync<PostgresException>(
            () => new FuncionesRepositorioEf(tercero).ListarParaCambiarAsync(default));
        Assert.Equal(PostgresErrorCodes.LockNotAvailable, otraFuncion.SqlState);
    }

    [Fact]
    public async Task No_se_puede_crear_una_funcion_en_otra_empresa()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var b = await BaseDePruebas.CrearEmpresa();
        var ajena = Funcion.Crear("Almacén", null).Valor;
        ajena.AsignarEmpresa(b);

        await using var db = BaseDePruebas.Contexto(a);
        db.Funciones.Add(ajena);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    [Fact]
    public async Task No_se_puede_asignar_una_funcion_de_otra_empresa_aunque_se_conozca_su_id()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var b = await BaseDePruebas.CrearEmpresa();
        Guid deB;
        await using (var dbB = BaseDePruebas.Contexto(b))
        {
            deB = (await dbB.Funciones.SingleAsync(f => f.Plantilla == Plantilla.Direccion)).Id;
        }

        var persona = Usuario.Crear(BaseDePruebas.CorreoAleatorio(), "Intrusa", "Pruebas", null).Valor;
        await using var db = BaseDePruebas.Contexto(a);
        db.Usuarios.Add(persona);
        db.Membresias.Add(Membresia.Crear(persona.Id, [deB]).Valor);

        // La llave foránea (empresa_id, funcion_id) no encuentra esa función en la empresa A.
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    [Fact]
    public async Task No_se_pueden_cambiar_ni_borrar_las_funciones_de_otra_empresa()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var b = await BaseDePruebas.CrearEmpresa();
        await BaseDePruebas.CrearPersona(b);

        await using (var db = BaseDePruebas.Contexto(a))
        {
            Assert.Equal(0, await db.Funciones.IgnoreQueryFilters().Where(f => f.EmpresaId == b)
                .ExecuteUpdateAsync(f => f.SetProperty(x => x.Nombre, "Cambiada")));
            Assert.Equal(0, await db.FuncionesDeMembresia.Where(f => f.EmpresaId == b).ExecuteDeleteAsync());
        }

        await using var dbB = BaseDePruebas.Contexto(b);
        Assert.Equal(["Ventas", "Administración", "Dirección"], Funcion.EnOrden(await dbB.Funciones.ToListAsync()).Select(f => f.Nombre));
        Assert.Single(await dbB.FuncionesDeMembresia.ToListAsync());
    }

    [Fact]
    public async Task Una_empresa_tiene_una_sola_Direccion_y_nombres_sin_repetir()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();

        await using (var db = BaseDePruebas.Contexto(empresa))
        {
            db.Funciones.Add(Funcion.Crear("Dirección general", Plantilla.Direccion).Valor);
            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
        }

        await using (var db = BaseDePruebas.Contexto(empresa))
        {
            db.Funciones.Add(Funcion.Crear("Ventas", null).Valor);
            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
        }
    }

    [Fact]
    public async Task Las_funciones_de_la_membresia_se_cargan_con_ella()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();
        var persona = await BaseDePruebas.CrearPersona(empresa, Plantilla.Direccion, Plantilla.Administracion);

        await using var db = BaseDePruebas.Contexto(empresa);
        var membresia = await db.Membresias.SingleAsync(m => m.UsuarioId == persona.Id);
        var esperadas = await db.Funciones.Where(f => f.Plantilla != Plantilla.Ventas).Select(f => f.Id).ToListAsync();

        Assert.Equal(esperadas.Order(), membresia.FuncionIds);
    }
}
