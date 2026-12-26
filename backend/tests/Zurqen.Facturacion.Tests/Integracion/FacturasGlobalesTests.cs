using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Infraestructura.Datos;
using Zurqen.Facturacion.Infraestructura.Facturas;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Integracion;

/// <summary>RF-FAC-14 y RNF-SEG-02: las ventas apartadas, contra PostgreSQL real con el rol de la app.</summary>
public sealed class FacturasGlobalesTests
{
    private static readonly string Cadena =
        Environment.GetEnvironmentVariable("ZURQEN_TEST_CS")
        ?? "Host=localhost;Database=zurqen_test;Username=zurqen_app;Password=zurqen_app_dev";

    private readonly Guid empresaA = Guid.CreateVersion7();
    private readonly Guid empresaB = Guid.CreateVersion7();

    private static FacturacionDbContext Contexto(Guid empresaId)
    {
        var empresa = new EmpresaActual();
        empresa.Establecer(empresaId);
        return new FacturacionDbContext(FacturacionDbContext.Opciones(Cadena, empresa));
    }

    private static Task<Resultado> Guardar(FacturacionDbContext db) => new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default);

    private static async Task<Resultado> Agregar(Guid empresaId, Factura factura)
    {
        await using var db = Contexto(empresaId);
        new FacturasRepositorioEf(db).Agregar(factura);
        return await Guardar(db);
    }

    private static async Task<IReadOnlyDictionary<string, string?>> Apartadas(Guid empresaId, Guid sucursalId, Guid? excepto = null)
    {
        await using var db = Contexto(empresaId);
        return await new FacturasRepositorioEf(db).BuscarVentasApartadasAsync(sucursalId, ["T-1", "T-2", "T-9"], excepto, default);
    }

    [Fact]
    public async Task Se_lee_como_se_guardo()
    {
        var datos = Crear.DatosGlobales();
        var factura = Factura.Crear(datos);
        Assert.True((await Agregar(empresaA, factura)).EsExito);

        await using var db = Contexto(empresaA);
        var leida = (await new FacturasRepositorioEf(db).ObtenerAsync(factura.Id, default))!;

        Assert.Equal((datos.Global, null, datos.Cliente), (leida.Global, leida.ClienteId, leida.Cliente));
        Assert.Equal(["T-1", "T-2"], leida.Partidas.Select(p => p.NumeroIdentificacion));
        Assert.Equal(["T-1", "T-2"], leida.VentasApartadas.Select(v => v.Folio).Order());
        Assert.Equivalent(factura.Documento, leida.Documento, strict: true);
    }

    [Fact]
    public async Task Cada_empresa_ve_y_aparta_solo_sus_ventas()
    {
        var datos = Crear.DatosGlobales();
        var deA = Factura.Crear(datos);
        Assert.True((await Agregar(empresaA, deA)).EsExito);

        Assert.Equal(["T-1", "T-2"], (await Apartadas(empresaA, datos.SucursalId)).Keys.Order());
        Assert.Empty(await Apartadas(empresaA, datos.SucursalId, deA.Id));
        Assert.Empty(await Apartadas(empresaA, Guid.CreateVersion7()));
        Assert.Empty(await Apartadas(empresaB, datos.SucursalId));
        Assert.True((await Agregar(empresaB, Factura.Crear(datos))).EsExito);

        await using var ajeno = Contexto(empresaB);
        var colada = Factura.Crear(Crear.DatosGlobales());
        colada.VentasApartadas[0].AsignarEmpresa(empresaA);
        ajeno.Facturas.Add(colada);
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => ajeno.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Fact]
    public async Task Dos_a_la_vez_no_apartan_la_misma_venta_y_eliminar_la_libera()
    {
        var datos = Crear.DatosGlobales();
        var primera = Factura.Crear(datos);
        Assert.True((await Agregar(empresaA, primera)).EsExito);

        Assert.IsType<ErrorDeConflicto>((await Agregar(empresaA, Factura.Crear(datos))).Error);

        await using (var db = Contexto(empresaA))
        {
            var repositorio = new FacturasRepositorioEf(db);
            repositorio.Eliminar((await repositorio.ObtenerParaCambiarAsync(primera.Id, default))!);
            Assert.True((await Guardar(db)).EsExito);
        }

        Assert.True((await Agregar(empresaA, Factura.Crear(datos))).EsExito);
    }

    [Fact]
    public async Task Al_editarla_conserva_unas_ventas_y_cambia_otras()
    {
        var datos = Crear.DatosGlobales();
        var factura = Factura.Crear(datos);
        await Agregar(empresaA, factura);
        var nuevos = Crear.DatosGlobales(("T-2", 10m, IvaDeVenta.Tasa16), ("T-9", 20m, IvaDeVenta.Tasa0)) with
        {
            SucursalId = datos.SucursalId, SerieId = datos.SerieId,
        };

        await using (var db = Contexto(empresaA))
        {
            var guardada = (await new FacturasRepositorioEf(db).ObtenerParaCambiarAsync(factura.Id, default))!;
            guardada.Editar(nuevos);
            guardada.Emitir(Crear.Emision(), await Cuenta(db), Crear.Ahora);
            Assert.True((await Guardar(db)).EsExito);
        }

        var apartadas = await Apartadas(empresaA, datos.SucursalId);
        Assert.Equal([("T-2", "F12"), ("T-9", "F12")], apartadas.OrderBy(a => a.Key).Select(a => (a.Key, a.Value)));
    }

    [Fact]
    public async Task Un_borrador_no_tiene_folio_que_decir()
    {
        var datos = Crear.DatosGlobales();
        await Agregar(empresaA, Factura.Crear(datos));

        Assert.All((await Apartadas(empresaA, datos.SucursalId)).Values, Assert.Null);
    }

    private async Task<Guid> Cuenta(FacturacionDbContext db)
    {
        var cuenta = Crear.Cuenta(empresaId: empresaA);
        db.CuentasDePac.Add(cuenta);
        await db.SaveChangesAsync();
        return cuenta.Id;
    }
}
