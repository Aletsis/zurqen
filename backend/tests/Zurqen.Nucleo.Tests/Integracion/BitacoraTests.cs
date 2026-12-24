using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Infraestructura.Bitacora;
using Zurqen.Nucleo.Infraestructura.Datos;
using Zurqen.Nucleo.Infraestructura.Tareas;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Integracion;

/// <summary>
/// RF-NUC-05, RNF-CUM-01 y RNF-SEG-02 (S1, D7): bitácora aislada por empresa e inmutable, escrita en la transacción
/// del cambio. Contra PostgreSQL real con el rol de la app.
/// </summary>
public sealed class BitacoraTests
{
    private static readonly IPAddress Ip = IPAddress.Parse("203.0.113.7");

    private static HttpContextAccessor ConPeticion(IPAddress? ip = null) =>
        new() { HttpContext = new DefaultHttpContext { Connection = { RemoteIpAddress = ip ?? Ip } } };

    private static BitacoraEf Bitacora(NucleoDbContext db, Guid? empresaId, Guid? usuarioId, IHttpContextAccessor? http = null, TareaActual? tarea = null) =>
        new(db, BaseDePruebas.Usuario(usuarioId), BaseDePruebas.Empresa(empresaId), http ?? ConPeticion(), tarea ?? new TareaActual());

    /// <summary>Registra y guarda en su propio contexto; regresa el registro leído de la base.</summary>
    private static async Task<RegistroDeBitacora> Registrar(
        Guid empresaId, Guid? usuarioId = null, string accion = "prueba.accion", object? antes = null,
        object? despues = null, IHttpContextAccessor? http = null, string entidad = "prueba", Guid? entidadId = null)
    {
        await using (var db = BaseDePruebas.Contexto(empresaId, usuarioId))
        {
            Bitacora(db, empresaId, usuarioId, http).Registrar(accion, entidad, entidadId ?? empresaId, antes, despues);
            await db.SaveChangesAsync();
        }

        // UUID v7 ordena por milisegundo: así cada registro cae en uno distinto.
        await Task.Delay(2);
        await using var lectura = BaseDePruebas.Contexto(empresaId);
        return await lectura.Bitacora.OrderByDescending(r => r.Id).FirstAsync();
    }

    private static PostgresException ErrorDePostgres(Exception e) =>
        e as PostgresException ?? Assert.IsType<PostgresException>(e.InnerException);

    [Fact]
    public async Task Guarda_quien_desde_que_ip_y_cuando_con_antes_y_despues_en_json()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();
        var persona = await BaseDePruebas.CrearPersona(empresa);
        var antes = DateTimeOffset.UtcNow.AddSeconds(-1);

        var registro = await Registrar(empresa, persona.Id, antes: new { Activo = false }, despues: new { Activo = true });

        Assert.Equal(empresa, registro.EmpresaId);
        Assert.Equal(persona.Id, registro.UsuarioId);
        Assert.Equal(OrigenDeRegistro.Web, registro.Origen);
        Assert.Equal(("prueba.accion", "prueba", (Guid?)empresa), (registro.Accion, registro.Entidad, registro.EntidadId));
        Assert.Equal(Ip, registro.Ip);
        Assert.InRange(registro.CreadoEn, antes, DateTimeOffset.UtcNow);
        Assert.False(JsonDocument.Parse(registro.Antes!).RootElement.GetProperty("activo").GetBoolean());
        Assert.True(JsonDocument.Parse(registro.Despues!).RootElement.GetProperty("activo").GetBoolean());
    }

    [Fact]
    public async Task Lo_que_hace_una_tarea_del_Worker_se_distingue_de_un_comando()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();
        var tarea = new TareaActual();
        tarea.Iniciar();
        await using var db = BaseDePruebas.Contexto(empresa);

        Bitacora(db, empresa, null, new HttpContextAccessor(), tarea).Registrar("prueba.accion", "prueba", empresa);
        await db.SaveChangesAsync();

        var registro = await db.Bitacora.AsNoTracking().SingleAsync();
        Assert.Equal((OrigenDeRegistro.Tarea, (Guid?)null), (registro.Origen, registro.UsuarioId));
    }

    [Fact]
    public async Task Sin_peticion_http_es_un_comando_de_consola_sin_persona_ni_ip()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();
        var persona = await BaseDePruebas.CrearPersona(empresa);

        var registro = await Registrar(empresa, persona.Id, http: new HttpContextAccessor());

        Assert.Equal(OrigenDeRegistro.Consola, registro.Origen);
        Assert.Null(registro.UsuarioId);
        Assert.Null(registro.Ip);
        Assert.Null(registro.Antes);
        Assert.Null(registro.Despues);
    }

    [Fact]
    public async Task Guarda_direcciones_ipv6()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();

        var registro = await Registrar(empresa, http: ConPeticion(IPAddress.IPv6Loopback));

        Assert.Equal(IPAddress.IPv6Loopback, registro.Ip);
    }

    [Fact]
    public async Task Sin_empresa_activa_no_registra()
    {
        await using var db = BaseDePruebas.Contexto(null);

        var ex = Assert.Throws<InvalidOperationException>(() => Bitacora(db, null, null).Registrar("a", "b", null));

        Assert.Equal("No hay empresa activa para registrar en la bitácora.", ex.Message);
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Una_accion_vacia_es_un_error_de_programacion()
    {
        var empresa = Guid.CreateVersion7();
        await using var db = BaseDePruebas.Contexto(empresa);

        var ex = Assert.Throws<ArgumentException>(() => Bitacora(db, empresa, null).Registrar(" ", "usuario", null));

        Assert.Equal("Registro de bitácora inválido: Uno o más datos no son válidos.", ex.Message);
    }

    [Fact]
    public async Task RNF_SEG_02_cada_empresa_solo_ve_su_bitacora()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var b = await BaseDePruebas.CrearEmpresa();
        var deA = await Registrar(a);
        var deB = await Registrar(b);

        await using var dbA = BaseDePruebas.Contexto(a);
        await using var sinEmpresa = BaseDePruebas.Contexto(null);

        Assert.Equal([deA.Id], await dbA.Bitacora.Select(r => r.Id).ToListAsync());
        Assert.False(await dbA.Bitacora.AnyAsync(r => r.Id == deB.Id));
        Assert.Equal(0, await sinEmpresa.Bitacora.CountAsync());
    }

    [Fact]
    public async Task RNF_SEG_02_no_se_puede_registrar_en_otra_empresa()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var b = await BaseDePruebas.CrearEmpresa();
        var ajeno = RegistroDeBitacora.Crear(null, OrigenDeRegistro.Web, "prueba.accion", "prueba", null, null, null, null).Valor;
        ajeno.AsignarEmpresa(b);

        await using var db = BaseDePruebas.Contexto(a);
        db.Bitacora.Add(ajeno);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ErrorDePostgres(ex).SqlState);
    }

    [Fact]
    public async Task RNF_CUM_01_la_app_no_puede_cambiar_borrar_ni_vaciar_la_bitacora()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();
        var registro = await Registrar(empresa);

        await using var db = BaseDePruebas.Contexto(empresa);
        var cambiar = await Assert.ThrowsAnyAsync<Exception>(() => db.Bitacora
            .Where(r => r.Id == registro.Id).ExecuteUpdateAsync(r => r.SetProperty(x => x.Accion, "otra")));
        var borrar = await Assert.ThrowsAnyAsync<Exception>(() => db.Bitacora
            .Where(r => r.Id == registro.Id).ExecuteDeleteAsync());
        var vaciar = await Assert.ThrowsAnyAsync<Exception>(
            () => db.Database.ExecuteSqlRawAsync("TRUNCATE nucleo.bitacora"));

        Assert.All(new[] { cambiar, borrar, vaciar },
            e => Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ErrorDePostgres(e).SqlState));
        Assert.Equal("prueba.accion", (await db.Bitacora.SingleAsync()).Accion);
    }

    [Fact]
    public async Task RNF_CUM_01_tampoco_se_cambia_desde_ef_al_modificar_la_entidad()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();
        await Registrar(empresa);

        await using var db = BaseDePruebas.Contexto(empresa);
        var registro = await db.Bitacora.SingleAsync();
        db.Entry(registro).Property(r => r.Accion).CurrentValue = "otra";

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ErrorDePostgres(ex).SqlState);
    }

    [Fact]
    public async Task RNF_CUM_01_los_triggers_que_rechazan_cambios_incluso_al_dueno_estan_activos()
    {
        await using var db = BaseDePruebas.Contexto(null);

        var triggers = await db.Database.SqlQuery<string>($"""
            SELECT t.tgname || ':' || t.tgenabled::text || ':' || p.proname AS "Value"
            FROM pg_trigger t JOIN pg_proc p ON p.oid = t.tgfoid
            WHERE t.tgrelid = 'nucleo.bitacora'::regclass AND NOT t.tgisinternal
            ORDER BY t.tgname
            """).ToListAsync();
        var acciones = await db.Database.SqlQuery<string>($"""
            SELECT event_manipulation AS "Value" FROM information_schema.triggers
            WHERE event_object_schema = 'nucleo' AND event_object_table = 'bitacora' ORDER BY 1
            """).ToListAsync();

        // 'O': se dispara siempre (no está deshabilitado). TRUNCATE no aparece en information_schema.
        Assert.Equal(
            ["bitacora_sin_cambios:O:rechazar_cambios_en_bitacora", "bitacora_sin_vaciar:O:rechazar_cambios_en_bitacora"],
            triggers);
        Assert.Equal(["DELETE", "UPDATE"], acciones);
    }

    [Fact]
    public async Task Una_transaccion_revertida_no_deja_registro()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();

        await using (var db = BaseDePruebas.Contexto(empresa))
        {
            await using var transaccion = await db.Database.BeginTransactionAsync();
            Bitacora(db, empresa, null).Registrar("prueba.accion", "prueba", null);
            await db.SaveChangesAsync();
            await transaccion.RollbackAsync();
        }

        await using var lectura = BaseDePruebas.Contexto(empresa);
        Assert.Equal(0, await lectura.Bitacora.CountAsync());
    }

    [Fact]
    public async Task Si_el_cambio_falla_el_registro_tampoco_se_guarda()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();
        await using (var db = BaseDePruebas.Contexto(empresa))
        {
            db.Series.Add(Crear.Serie("A", sucursal: await BaseDePruebas.Matriz(db)));
            await db.SaveChangesAsync();
        }

        await using (var db = BaseDePruebas.Contexto(empresa))
        {
            db.Series.Add(Crear.Serie("A", sucursal: await BaseDePruebas.Matriz(db)));
            Bitacora(db, empresa, null).Registrar("serie.creada", "serie", null);
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await using var lectura = BaseDePruebas.Contexto(empresa);
        Assert.Equal(0, await lectura.Bitacora.CountAsync());
    }

    [Fact]
    public async Task La_consulta_va_del_mas_reciente_al_mas_antiguo_con_el_nombre_de_quien_lo_hizo()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();
        var persona = await BaseDePruebas.CrearPersona(empresa);
        var primero = await Registrar(empresa, persona.Id);
        var segundo = await Registrar(empresa, http: new HttpContextAccessor());
        var tercero = await Registrar(empresa, persona.Id);

        await using var db = BaseDePruebas.Contexto(empresa);
        var repositorio = new BitacoraRepositorioEf(db);
        var todo = new FiltroDeBitacora(null, null, null, null);
        var pagina1 = await repositorio.ListarAsync(todo, SolicitudDePagina.Crear(null, 2).Valor, default);
        var pagina2 = await repositorio.ListarAsync(
            todo, SolicitudDePagina.Crear(CursorDePagina.Codificar(segundo.Id), 2).Valor, default);

        Assert.Equal([tercero.Id, segundo.Id, primero.Id], pagina1.Select(l => l.Registro.Id));
        Assert.Equal(("Persona de prueba", persona.Correo.Valor), (pagina1[0].Nombre, pagina1[0].Correo));
        Assert.Equal((null, null), (pagina1[1].Nombre, pagina1[1].Correo));
        Assert.Equal([primero.Id], pagina2.Select(l => l.Registro.Id));
    }

    [Fact]
    public async Task La_consulta_filtra_por_persona_accion_y_fechas()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();
        var ana = await BaseDePruebas.CrearPersona(empresa);
        var beto = await BaseDePruebas.CrearPersona(empresa);
        var r1 = await Registrar(empresa, ana.Id, "sesion.iniciada");
        var r2 = await Registrar(empresa, beto.Id, "sesion.iniciada");
        var r3 = await Registrar(empresa, ana.Id, "segundo-factor.activado");
        var r4 = await Registrar(empresa, ana.Id, "sesion.iniciada");

        await using var db = BaseDePruebas.Contexto(empresa);
        var repositorio = new BitacoraRepositorioEf(db);
        var pagina = SolicitudDePagina.Crear(null, 50).Valor;
        async Task<IEnumerable<Guid>> Ids(FiltroDeBitacora filtro) =>
            (await repositorio.ListarAsync(filtro, pagina, default)).Select(l => l.Registro.Id);

        Assert.Equal([r4.Id, r3.Id, r1.Id], await Ids(new(ana.Id, null, null, null)));
        Assert.Equal([r4.Id, r2.Id, r1.Id], await Ids(new(null, "sesion.iniciada", null, null)));
        Assert.Equal([r4.Id, r1.Id], await Ids(new(ana.Id, "sesion.iniciada", null, null)));
        // desde se incluye y hasta no: con las fechas guardadas (PostgreSQL redondea a microsegundos).
        Assert.Equal([r3.Id, r2.Id], await Ids(new(null, null, r2.CreadoEn, r4.CreadoEn)));
        Assert.Equal([r4.Id], await Ids(new(null, null, r4.CreadoEn, null)));
        Assert.Equal([r1.Id], await Ids(new(null, null, null, r2.CreadoEn)));
        Assert.Empty(await Ids(new(null, "no.existe", null, null)));
    }

    [Fact]
    public async Task La_consulta_trae_a_la_persona_afectada_y_el_filtro_por_persona_incluye_lo_que_se_hizo_sobre_ella()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();
        var ana = await BaseDePruebas.CrearPersona(empresa);
        var beto = await BaseDePruebas.CrearPersona(empresa);
        const string usuario = AccionesDelNucleo.EntidadUsuario;
        var entra = await Registrar(empresa, ana.Id, "sesion.iniciada", entidad: usuario, entidadId: ana.Id);
        var restablece = await Registrar(
            empresa, ana.Id, "segundo-factor.restablecido", entidad: usuario, entidadId: beto.Id);
        var betoEntra = await Registrar(empresa, beto.Id, "sesion.iniciada", entidad: usuario, entidadId: beto.Id);
        // El mismo id en otra entidad no es una persona: ni se muestra como afectada ni entra en el filtro.
        var otraEntidad = await Registrar(empresa, ana.Id, "serie.creada", entidad: "serie", entidadId: beto.Id);

        await using var db = BaseDePruebas.Contexto(empresa);
        var repositorio = new BitacoraRepositorioEf(db);
        var pagina = SolicitudDePagina.Crear(null, 50).Valor;
        async Task<IReadOnlyList<RegistroConUsuario>> Listar(Guid? persona) =>
            await repositorio.ListarAsync(new(persona, null, null, null), pagina, default);

        var todos = (await Listar(null)).ToDictionary(l => l.Registro.Id);
        Assert.Equal(
            (ana.Correo.Valor, beto.Correo.Valor),
            (todos[restablece.Id].Correo, todos[restablece.Id].CorreoDeLaPersonaAfectada));
        Assert.Equal("Persona de prueba", todos[restablece.Id].NombreDeLaPersonaAfectada);
        Assert.Equal(ana.Correo.Valor, todos[entra.Id].CorreoDeLaPersonaAfectada);
        Assert.Equal((null, null), (todos[otraEntidad.Id].NombreDeLaPersonaAfectada, todos[otraEntidad.Id].CorreoDeLaPersonaAfectada));
        Assert.Equal([betoEntra.Id, restablece.Id], (await Listar(beto.Id)).Select(l => l.Registro.Id));
        Assert.Equal([otraEntidad.Id, restablece.Id, entra.Id], (await Listar(ana.Id)).Select(l => l.Registro.Id));
    }
}
