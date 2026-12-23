using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Dominio.Series;
using Zurqen.Nucleo.Dominio.Sucursales;
using Zurqen.Nucleo.Infraestructura.Series;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Integracion;

/// <summary>RF-NUC-09 contra PostgreSQL real, con el rol de la app.</summary>
public sealed class SeriesRepositorioEfTests
{
    private static async Task<(Guid EmpresaId, Sucursal Matriz)> Empresa()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        await using var db = BaseDePruebas.Contexto(empresaId);
        return (empresaId, await BaseDePruebas.Matriz(db));
    }

    private static async Task Guardar(Guid empresaId, params object[] entidades)
    {
        await using var db = BaseDePruebas.Contexto(empresaId);
        db.AddRange(entidades);
        await db.SaveChangesAsync();
    }

    private static async Task<string> ErrorAlGuardar(Guid empresaId, params object[] entidades)
    {
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => Guardar(empresaId, entidades));
        return Assert.IsType<PostgresException>(ex.InnerException).ConstraintName!;
    }

    [Fact]
    public async Task Pagina_por_cursor_sin_repetir_ni_saltar()
    {
        var (empresaId, matriz) = await Empresa();
        await Guardar(
            empresaId, Crear.Serie("A", sucursal: matriz), Crear.Serie("B", sucursal: matriz), Crear.Serie("C", sucursal: matriz));

        await using var lectura = BaseDePruebas.Contexto(empresaId);
        var repositorio = new SeriesRepositorioEf(lectura);
        var vistos = new List<string>();
        string? cursor = null;
        do
        {
            var solicitud = SolicitudDePagina.Crear(cursor, 2).Valor;
            var pagina = Pagina.Crear(
                await repositorio.ListarAsync(null, solicitud, default), solicitud, s => s.Prefijo.Valor);
            vistos.AddRange(pagina.Elementos);
            cursor = pagina.SiguienteCursor;
        }
        while (cursor is not null);

        // UUID v7 ordena por milisegundo; dentro del mismo milisegundo el orden es arbitrario pero estable.
        Assert.Equal(["A", "B", "C"], vistos.Order());
    }

    [Fact]
    public async Task Lista_solo_las_de_la_sucursal_indicada()
    {
        var (empresaId, matriz) = await Empresa();
        var norte = Crear.Sucursal();
        await Guardar(empresaId, norte);
        await Guardar(empresaId, Crear.Serie("A", sucursal: matriz), Crear.Serie("N", sucursal: norte));

        await using var db = BaseDePruebas.Contexto(empresaId);
        var deNorte = await new SeriesRepositorioEf(db)
            .ListarAsync(norte.Id, SolicitudDePagina.Crear(null, null).Valor, default);

        Assert.Equal(["N"], deNorte.Select(s => s.Prefijo.Valor));
    }

    [Fact]
    public async Task Existe_compara_por_tipo_y_prefijo_y_puede_excluir_a_la_propia()
    {
        var (empresaId, matriz) = await Empresa();
        var serie = Crear.Serie("COT", sucursal: matriz);
        await Guardar(empresaId, serie);
        await using var db = BaseDePruebas.Contexto(empresaId);
        var repositorio = new SeriesRepositorioEf(db);

        Assert.True(await repositorio.ExisteAsync(TipoDocumento.Cotizacion, Crear.Prefijo("cot"), null, default));
        Assert.False(await repositorio.ExisteAsync(TipoDocumento.Cotizacion, Crear.Prefijo("cot"), serie.Id, default));
        Assert.False(await repositorio.ExisteAsync(TipoDocumento.Factura, Crear.Prefijo("COT"), null, default));
    }

    [Fact]
    public async Task Guardar_un_duplicado_regresa_conflicto_en_lugar_de_excepcion()
    {
        var (empresaId, matriz) = await Empresa();
        await using var db = BaseDePruebas.Contexto(empresaId);
        db.Series.AddRange(Crear.Serie("DUP", sucursal: matriz), Crear.Serie("DUP", sucursal: matriz));

        var resultado = await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default);

        var error = Assert.IsType<ErrorDeConflicto>(resultado.Error);
        Assert.Equal("El registro ya existe.", error.Mensaje);
    }

    [Fact]
    public async Task Obtener_regresa_la_serie_guardada_o_null()
    {
        var (empresaId, matriz) = await Empresa();
        var serie = Crear.Serie("OBT", TipoDocumento.Pago, matriz, predeterminada: true);
        await Guardar(empresaId, serie);

        await using var lectura = BaseDePruebas.Contexto(empresaId);
        var repositorio = new SeriesRepositorioEf(lectura);
        var leida = (await repositorio.ObtenerAsync(serie.Id, default))!;

        Assert.Equal(
            ("OBT", TipoDocumento.Pago, matriz.Id, 1L, true, true),
            (leida.Prefijo.Valor, leida.TipoDocumento, leida.SucursalId, leida.SiguienteFolio, leida.Activa,
                leida.Predeterminada));
        Assert.Null(await repositorio.ObtenerAsync(Guid.CreateVersion7(), default));
        Assert.Null(await repositorio.ObtenerParaCambiarAsync(Guid.CreateVersion7(), default));
    }

    [Fact]
    public async Task La_base_rechaza_dos_predeterminadas_y_una_sucursal_de_otra_empresa()
    {
        var (empresaId, matriz) = await Empresa();
        var (_, ajena) = await Empresa();

        Assert.Equal(
            "ix_series_sucursal_id_tipo_documento",
            await ErrorAlGuardar(
                empresaId,
                Crear.Serie("A", sucursal: matriz, predeterminada: true),
                Crear.Serie("B", sucursal: matriz, predeterminada: true)));
        Assert.Equal(
            "fk_series_sucursales_empresa_id_sucursal_id",
            await ErrorAlGuardar(empresaId, Crear.Serie("A", sucursal: ajena)));
    }

    [Fact]
    public async Task La_predeterminada_pasa_de_una_a_otra()
    {
        var (empresaId, matriz) = await Empresa();
        var a = Crear.Serie("A", sucursal: matriz, predeterminada: true);
        var b = Crear.Serie("B", sucursal: matriz);
        await Guardar(empresaId, a, b, Crear.Serie("P", TipoDocumento.Pago, matriz, predeterminada: true));

        await using (var db = BaseDePruebas.Contexto(empresaId))
        {
            var repositorio = new SeriesRepositorioEf(db);
            await repositorio.BloquearCambiosAsync(default);
            var nueva = (await repositorio.ObtenerParaCambiarAsync(b.Id, default))!;
            var anterior = await repositorio.ObtenerPredeterminadaAsync(matriz.Id, TipoDocumento.Cotizacion, default);
            Assert.Equal(a.Id, anterior!.Id);
            nueva.HacerPredeterminada();
            await repositorio.QuitarPredeterminadaAsync(anterior.Id, default);
            Assert.True((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default)).EsExito);
        }

        await using var lectura = BaseDePruebas.Contexto(empresaId);
        Assert.Equal(
            ["B", "P"],
            (await lectura.Series.Where(s => s.Predeterminada).ToListAsync()).Select(s => s.Prefijo.Valor).Order());
        Assert.Null(await new SeriesRepositorioEf(lectura)
            .ObtenerPredeterminadaAsync(matriz.Id, TipoDocumento.Factura, default));
    }

    [Fact]
    public async Task Hay_otra_activa_solo_cuenta_las_de_su_tipo_y_su_sucursal()
    {
        var (empresaId, matriz) = await Empresa();
        var norte = Crear.Sucursal();
        var serie = Crear.Serie("A", sucursal: matriz);
        var desactivada = Crear.Serie("B", sucursal: matriz);
        desactivada.Desactivar(true);
        await Guardar(empresaId, norte);
        await Guardar(
            empresaId, serie, desactivada, Crear.Serie("P", TipoDocumento.Pago, matriz), Crear.Serie("N", sucursal: norte));
        await using var db = BaseDePruebas.Contexto(empresaId);
        var repositorio = new SeriesRepositorioEf(db);

        Assert.False(await repositorio.HayOtraActivaAsync(serie, default));
        Assert.True(await repositorio.HayOtraActivaAsync(desactivada, default));
    }

    [Fact]
    public async Task Una_serie_no_cambia_de_sucursal_ni_de_tipo()
    {
        var (empresaId, matriz) = await Empresa();
        var serie = Crear.Serie("A", sucursal: matriz);
        await Guardar(empresaId, serie);
        await using var db = BaseDePruebas.Contexto(empresaId);

        var ex = await Assert.ThrowsAsync<PostgresException>(() => db.Series
            .Where(s => s.Id == serie.Id)
            .ExecuteUpdateAsync(c => c.SetProperty(s => s.TipoDocumento, TipoDocumento.Pago)));

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
    }

    [Fact]
    public async Task Leerla_para_cambiar_detiene_a_quien_quiera_tomar_un_folio()
    {
        var (empresaId, matriz) = await Empresa();
        var serie = Crear.Serie("A", sucursal: matriz);
        await Guardar(empresaId, serie);
        await using var cambio = BaseDePruebas.Contexto(empresaId);
        await new SeriesRepositorioEf(cambio).ObtenerParaCambiarAsync(serie.Id, default);

        await using var toma = BaseDePruebas.Contexto(empresaId);
        await toma.Database.BeginTransactionAsync();
        await toma.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '200ms'");
        // EF Core envuelve el error de una consulta que se puede reintentar.
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => new FoliadorEf(toma)
            .TomarSiguienteAsync(serie.Id, TipoDocumento.Cotizacion, default));

        Assert.Equal(
            PostgresErrorCodes.LockNotAvailable, Assert.IsType<PostgresException>(ex.GetBaseException()).SqlState);
    }

    [Fact]
    public async Task Dos_cambios_de_series_simultaneos_se_esperan()
    {
        var (empresaId, _) = await Empresa();
        await using var primero = BaseDePruebas.Contexto(empresaId);
        await new SeriesRepositorioEf(primero).BloquearCambiosAsync(default);

        await using var segundo = BaseDePruebas.Contexto(empresaId);
        await segundo.Database.BeginTransactionAsync();
        await segundo.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '200ms'");
        var ex = await Assert.ThrowsAsync<PostgresException>(
            () => new SeriesRepositorioEf(segundo).BloquearCambiosAsync(default));

        Assert.Equal(PostgresErrorCodes.LockNotAvailable, ex.SqlState);
    }

    [Fact]
    public async Task Lista_las_activas_de_un_tipo_solo_de_su_empresa()
    {
        var (empresaId, matriz) = await Empresa();
        var (otraId, otraMatriz) = await Empresa();
        var primera = Crear.Serie("A", TipoDocumento.Factura, matriz, predeterminada: true);
        var cerrada = Crear.Serie("B", TipoDocumento.Factura, matriz);
        cerrada.Desactivar(hayOtraActiva: true);
        await Guardar(empresaId, primera, cerrada, Crear.Serie("C", sucursal: matriz));
        await Guardar(otraId, Crear.Serie("D", TipoDocumento.Factura, otraMatriz));

        await using var db = BaseDePruebas.Contexto(empresaId);
        var activas = await new SeriesRepositorioEf(db).ListarActivasAsync(TipoDocumento.Factura, default);

        Assert.Equal([primera.Id], activas.Select(s => s.Id));
    }
}
