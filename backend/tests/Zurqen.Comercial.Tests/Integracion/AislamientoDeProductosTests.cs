using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Comercial.Dominio.Productos;
using Zurqen.Comercial.Infraestructura.Datos;
using Zurqen.Comercial.Infraestructura.Productos;
using Zurqen.Comercial.Tests.Soporte;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Infraestructura;

namespace Zurqen.Comercial.Tests.Integracion;

/// <summary>
/// RF-COM-03 y RNF-SEG-02: los productos de una empresa no se ven ni se cambian desde otra. Contra PostgreSQL real con el
/// rol de la app: con zurqen_owner, una fuga quedaría oculta.
/// </summary>
public sealed class AislamientoDeProductosTests
{
    private static readonly string Cadena =
        Environment.GetEnvironmentVariable("ZURQEN_TEST_CS")
        ?? "Host=localhost;Database=zurqen_test;Username=zurqen_app;Password=zurqen_app_dev";

    private readonly Guid empresaA = Guid.CreateVersion7();
    private readonly Guid empresaB = Guid.CreateVersion7();

    private static ComercialDbContext Contexto(Guid? empresaId)
    {
        var empresa = new EmpresaActual();
        if (empresaId is { } id)
        {
            empresa.Establecer(id);
        }

        return new ComercialDbContext(ComercialDbContext.Opciones(Cadena, empresa));
    }

    private static async Task Guardar(Guid empresaId, params Producto[] nuevos)
    {
        await using var db = Contexto(empresaId);
        var repositorio = new ProductosRepositorioEf(db);
        foreach (var producto in nuevos)
        {
            repositorio.Agregar(producto);
        }

        Assert.True((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default)).EsExito);
    }

    private static async Task<IReadOnlyList<string>> Listar(
        Guid? empresaId, string? buscar = null, string? cursor = null, int? limite = null)
    {
        await using var db = Contexto(empresaId);
        var leidos = await new ProductosRepositorioEf(db).ListarActivosAsync(
            TextoDeBusqueda.Palabras(buscar), SolicitudDePagina.Crear(cursor, limite).Valor, default);
        return [.. leidos.Select(p => p.Descripcion)];
    }

    [Fact]
    public async Task Cada_empresa_ve_solo_sus_productos()
    {
        var (deA, deB) = (Crear.Producto("De A"), Crear.Producto("De B"));
        await Guardar(empresaA, deA);
        await Guardar(empresaB, deB);

        await using var db = Contexto(empresaA);
        var repositorio = new ProductosRepositorioEf(db);

        Assert.Equal(["De A"], await Listar(empresaA));
        Assert.Equal(["De B"], await Listar(empresaB));
        Assert.Empty(await Listar(null));
        var leido = Assert.Single(await repositorio.ObtenerAsync([deA.Id, deB.Id], default));
        Assert.Equal((deA.Id, empresaA), (leido.Id, leido.EmpresaId));
        Assert.Null(await repositorio.ObtenerActivoParaCambiarAsync(deB.Id, default));
    }

    [Fact]
    public async Task No_se_puede_crear_un_producto_en_otra_empresa()
    {
        var ajeno = Crear.Producto();
        ajeno.AsignarEmpresa(empresaB);

        await using var db = Contexto(empresaA);
        db.Productos.Add(ajeno);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    [Fact]
    public async Task No_se_pueden_cambiar_los_productos_de_otra_empresa_ni_borrar_los_propios()
    {
        var (deA, deB) = (Crear.Producto(), Crear.Producto());
        await Guardar(empresaA, deA);
        await Guardar(empresaB, deB);

        await using var db = Contexto(empresaA);

        Assert.Equal(0, await db.Productos.Where(p => p.Id == deB.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Activo, false)));
        var ex = await Assert.ThrowsAsync<PostgresException>(
            () => db.Productos.Where(p => p.Id == deA.Id).ExecuteDeleteAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
    }

    [Fact]
    public async Task Todos_los_datos_se_guardan_y_el_precio_no_pierde_decimales()
    {
        var producto = Crear.Producto("Tornillo", "999999999999.123456");
        await Guardar(empresaA, producto);

        await using var db = Contexto(empresaA);
        var leido = Assert.Single(await new ProductosRepositorioEf(db).ObtenerAsync([producto.Id], default));

        Assert.Equal(
            ("Tornillo", "LAP-01", "43211503", "H87", 999999999999.123456m, "02", IvaPorDefecto.Tasa16, true),
            (leido.Descripcion, leido.NumeroIdentificacion, leido.ClaveProdServ, leido.ClaveUnidad, leido.PrecioUnitario,
                leido.ObjetoImp, leido.Iva, leido.Activo));
    }

    [Fact]
    public async Task El_dado_de_baja_no_se_lista_ni_se_cambia_pero_se_puede_leer()
    {
        var producto = Crear.Producto();
        await Guardar(empresaA, producto);

        await using var db = Contexto(empresaA);
        var repositorio = new ProductosRepositorioEf(db);
        (await repositorio.ObtenerActivoParaCambiarAsync(producto.Id, default))!.Desactivar();
        Assert.True((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default)).EsExito);

        Assert.Empty(await Listar(empresaA));
        Assert.Null(await repositorio.ObtenerActivoParaCambiarAsync(producto.Id, default));
        Assert.False(Assert.Single(await repositorio.ObtenerAsync([producto.Id], default)).Activo);
    }

    [Fact]
    public async Task La_base_no_admite_precio_en_cero_ni_iva_que_no_corresponde_al_objeto()
    {
        var producto = Crear.Producto();
        await Guardar(empresaA, producto);

        await using var db = Contexto(empresaA);
        var propio = db.Productos.Where(p => p.Id == producto.Id);
        var enCero = await Assert.ThrowsAsync<PostgresException>(
            () => propio.ExecuteUpdateAsync(s => s.SetProperty(p => p.PrecioUnitario, 0m)));
        var sinIva = await Assert.ThrowsAsync<PostgresException>(
            () => propio.ExecuteUpdateAsync(s => s.SetProperty(p => p.Iva, (IvaPorDefecto?)null)));

        await propio.ExecuteUpdateAsync(s => s.SetProperty(p => p.RetencionDeIva, RetencionDeIva.DosTercerasPartes));
        Assert.Equal(RetencionDeIva.DosTercerasPartes, await propio.Select(p => p.RetencionDeIva).SingleAsync());
        var retencionSinIva = await Assert.ThrowsAsync<PostgresException>(
            () => propio.ExecuteUpdateAsync(s => s.SetProperty(p => p.Iva, IvaPorDefecto.Tasa0)));

        Assert.Equal("ck_productos_retencion_con_iva", retencionSinIva.ConstraintName);
        Assert.Equal("ck_productos_precio_positivo", enCero.ConstraintName);
        Assert.Equal("ck_productos_iva_segun_objeto", sinIva.ConstraintName);
    }

    [Fact]
    public async Task Busca_por_numero_descripcion_o_clave_sin_acentos_y_con_texto_literal()
    {
        await Guardar(empresaA, Crear.Producto("Cámara web"), Crear.Producto(@"Descuento 100% \ total"));

        Assert.Equal(["Cámara web"], await Listar(empresaA, "WEB camara"));
        Assert.Equal(2, (await Listar(empresaA, "lap-01 4321")).Count);
        Assert.Equal([@"Descuento 100% \ total"], await Listar(empresaA, "%"));
        Assert.Equal([@"Descuento 100% \ total"], await Listar(empresaA, @"\"));
        Assert.Empty(await Listar(empresaA, "nada"));
    }

    [Fact]
    public async Task Pagina_en_orden_de_alta()
    {
        var (uno, dos) = (Crear.Producto("Uno"), Crear.Producto("Dos"));
        await Guardar(empresaA, uno, dos);
        var orden = new[] { uno, dos }.OrderBy(p => p.Id).ToList();

        Assert.Equal(orden.Select(p => p.Descripcion), await Listar(empresaA));
        Assert.Equal(
            [orden[1].Descripcion], await Listar(empresaA, cursor: CursorDePagina.Codificar(orden[0].Id), limite: 1));
    }
}
