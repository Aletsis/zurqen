using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Infraestructura.Datos;
using Zurqen.Nucleo.Infraestructura.Sucursales;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Integracion;

/// <summary>S2, D4: los módulos que usa una petición se guardan juntos o no se guardan. Contra PostgreSQL real.</summary>
public sealed class TransaccionCompartidaTests
{
    private static async Task<IReadOnlyList<string>> Claves(Guid empresaId)
    {
        await using var db = BaseDePruebas.Contexto(empresaId);
        return await db.Sucursales.Select(s => s.Clave).OrderBy(c => c).ToListAsync();
    }

    [Fact]
    public async Task Guarda_los_cambios_de_todos_los_modulos_y_suelta_la_transaccion()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        await using var peticion = new PeticionDePrueba(empresaId);
        // Con varias filas cada contexto abriría su propia transacción si no estuviera ya en la compartida.
        peticion.Nucleo.Sucursales.AddRange(Crear.Sucursal("A"), Crear.Sucursal("B"));
        peticion.Otro.Sucursales.AddRange(Crear.Sucursal("C"), Crear.Sucursal("D"));

        Assert.True((await peticion.UnidadDeTrabajo.GuardarCambiosAsync(default)).EsExito);

        Assert.Equal(["A", "B", "C", "D", "MATRIZ"], await Claves(empresaId));
        Assert.Null(peticion.Nucleo.Database.CurrentTransaction);
        Assert.Null(peticion.Otro.Database.CurrentTransaction);

        // La misma petición puede guardar otra vez.
        peticion.Otro.Sucursales.Add(Crear.Sucursal("E"));
        Assert.True((await peticion.UnidadDeTrabajo.GuardarCambiosAsync(default)).EsExito);
        Assert.Equal(["A", "B", "C", "D", "E", "MATRIZ"], await Claves(empresaId));
    }

    [Fact]
    public async Task Si_un_modulo_choca_tampoco_queda_lo_del_otro()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        await using var peticion = new PeticionDePrueba(empresaId);
        peticion.Nucleo.Sucursales.Add(Crear.Sucursal("A"));
        peticion.Otro.Sucursales.Add(Crear.Sucursal("MATRIZ"));

        Assert.IsType<ErrorDeConflicto>((await peticion.UnidadDeTrabajo.GuardarCambiosAsync(default)).Error);

        Assert.Equal(["MATRIZ"], await Claves(empresaId));
        Assert.Null(peticion.Nucleo.Database.CurrentTransaction);
        Assert.Null(peticion.Otro.Database.CurrentTransaction);
    }

    [Fact]
    public async Task La_abre_cualquiera_de_los_modulos_y_los_demas_entran_en_ella()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        await using (var peticion = new PeticionDePrueba(empresaId))
        {
            await peticion.Otro.Database.BeginTransactionAsync();
            await peticion.Transaccion.IniciarAsync(default);
            await peticion.Transaccion.IniciarAsync(default);
            peticion.Nucleo.Sucursales.Add(Crear.Sucursal("A"));
            await peticion.Nucleo.SaveChangesAsync();

            Assert.Equal(2, await peticion.Otro.Sucursales.CountAsync());
        }

        // Nadie la confirmó: se revirtió con la petición.
        Assert.Equal(["MATRIZ"], await Claves(empresaId));
    }

    [Fact]
    public async Task El_candado_de_la_empresa_no_estorba_a_quien_inserta_filas_de_la_empresa()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        await using var bloqueo = BaseDePruebas.Contexto(empresaId);
        await new SucursalesRepositorioEf(bloqueo).BloquearEstadosAsync(default);

        await using var db = BaseDePruebas.Contexto(empresaId);
        db.Database.SetCommandTimeout(5);
        db.Sucursales.Add(Crear.Sucursal("A"));
        await db.SaveChangesAsync();

        Assert.Equal(["A", "MATRIZ"], await Claves(empresaId));
    }

    [Fact]
    public async Task El_registro_comparte_la_conexion_y_la_transaccion_por_peticion()
    {
        var servicios = new ServiceCollection();
        servicios.AgregarContexto<NucleoDbContext>(Configuracion(BaseDePruebas.ConnectionString), NucleoDbContext.Esquema);
        await using var proveedor = servicios.BuildServiceProvider(validateScopes: true);
        await using var una = proveedor.CreateAsyncScope();
        await using var otra = proveedor.CreateAsyncScope();

        var db = una.ServiceProvider.GetRequiredService<NucleoDbContext>();

        Assert.Same(una.ServiceProvider.GetRequiredService<NpgsqlConnection>(), db.Database.GetDbConnection());
        Assert.Same(una.ServiceProvider.GetRequiredService<TransaccionCompartida>(), db.Transaccion);
        Assert.IsType<UnidadDeTrabajoEf>(una.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>());
        Assert.NotSame(db.Transaccion, otra.ServiceProvider.GetRequiredService<NucleoDbContext>().Transaccion);
    }

    [Fact]
    public void Sin_cadena_de_conexion_dice_como_definirla()
    {
        var servicios = new ServiceCollection();
        servicios.AgregarContexto<NucleoDbContext>(Configuracion(null), NucleoDbContext.Esquema);
        using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        var ex = Assert.Throws<InvalidOperationException>(
            () => alcance.ServiceProvider.GetRequiredService<NucleoDbContext>());

        Assert.Equal(
            "Falta ConnectionStrings:Zurqen. En desarrollo, defínela con dotnet user-secrets (ver README).", ex.Message);
    }

    private static IConfiguration Configuracion(string? cadena) => new ConfigurationBuilder()
        .AddInMemoryCollection([new("ConnectionStrings:Zurqen", cadena)])
        .Build();
}
