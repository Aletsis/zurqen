using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Comercial.Infraestructura.Clientes;
using Zurqen.Comercial.Infraestructura.Datos;
using Zurqen.Comercial.Tests.Soporte;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;

namespace Zurqen.Comercial.Tests.Integracion;

/// <summary>
/// RF-COM-01, RF-COM-02 y RNF-SEG-02: los clientes de una empresa no se ven ni se cambian desde otra. Contra PostgreSQL
/// real con el rol de la app: con zurqen_owner, una fuga quedaría oculta.
/// </summary>
public sealed class AislamientoDeClientesTests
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

    private static async Task<Resultado> Guardar(Guid empresaId, params Cliente[] nuevos)
    {
        await using var db = Contexto(empresaId);
        var repositorio = new ClientesRepositorioEf(db);
        foreach (var cliente in nuevos)
        {
            repositorio.Agregar(cliente);
        }

        return await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default);
    }

    private static async Task<IReadOnlyList<string>> Rfcs(
        Guid? empresaId, string? buscar = null, string? cursor = null, int? limite = null)
    {
        await using var db = Contexto(empresaId);
        var leidos = await new ClientesRepositorioEf(db).ListarActivosAsync(
            TextoDeBusqueda.Palabras(buscar), SolicitudDePagina.Crear(cursor, limite).Valor, default);
        return [.. leidos.Select(c => c.Rfc?.Valor ?? c.Nombre)];
    }

    [Fact]
    public async Task Dos_empresas_pueden_tener_el_mismo_rfc_y_cada_una_ve_solo_a_los_suyos()
    {
        var (deA, deB) = (Crear.Cliente(), Crear.Cliente());
        Assert.True((await Guardar(empresaA, deA)).EsExito);
        Assert.True((await Guardar(empresaB, deB)).EsExito);

        await using var db = Contexto(empresaA);
        var repositorio = new ClientesRepositorioEf(db);

        Assert.Equal(["ABC010101AB1"], await Rfcs(empresaA));
        Assert.Equal(empresaA, (await repositorio.ObtenerAsync(deA.Id, default))!.EmpresaId);
        Assert.Null(await repositorio.ObtenerAsync(deB.Id, default));
        Assert.Null(await repositorio.ObtenerActivoParaCambiarAsync(deB.Id, default));
        Assert.Empty(await Rfcs(null));
    }

    [Fact]
    public async Task No_se_puede_crear_un_cliente_en_otra_empresa()
    {
        var ajeno = Crear.Cliente();
        ajeno.AsignarEmpresa(empresaB);

        await using var db = Contexto(empresaA);
        db.Clientes.Add(ajeno);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    [Fact]
    public async Task No_se_pueden_cambiar_los_clientes_de_otra_empresa_ni_borrar_los_propios()
    {
        var (deA, deB) = (Crear.Cliente(), Crear.Cliente());
        await Guardar(empresaA, deA);
        await Guardar(empresaB, deB);

        await using var db = Contexto(empresaA);

        Assert.Equal(0, await db.Clientes.Where(c => c.Id == deB.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Activo, false)));
        var ex = await Assert.ThrowsAsync<PostgresException>(
            () => db.Clientes.Where(c => c.Id == deA.Id).ExecuteDeleteAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
    }

    [Fact]
    public async Task RF_COM_02_el_rfc_es_unico_solo_entre_los_clientes_activos()
    {
        var primero = Crear.Cliente();
        await Guardar(empresaA, primero);

        await using (var db = Contexto(empresaA))
        {
            var repositorio = new ClientesRepositorioEf(db);
            Assert.True(await repositorio.ExisteRfcActivoAsync(primero.Rfc!, null, default));
            Assert.False(await repositorio.ExisteRfcActivoAsync(primero.Rfc!, primero.Id, default));
            Assert.False(await repositorio.ExisteRfcActivoAsync(Rfc.Crear("XYZ010101AB1").Valor, null, default));
        }

        Assert.IsType<ErrorDeConflicto>((await Guardar(empresaA, Crear.Cliente())).Error);

        await using (var db = Contexto(empresaA))
        {
            var repositorio = new ClientesRepositorioEf(db);
            (await repositorio.ObtenerActivoParaCambiarAsync(primero.Id, default))!.Desactivar();
            Assert.True((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default)).EsExito);
            Assert.False(await repositorio.ExisteRfcActivoAsync(primero.Rfc!, null, default));
            Assert.Null(await repositorio.ObtenerActivoParaCambiarAsync(primero.Id, default));
            Assert.False((await repositorio.ObtenerAsync(primero.Id, default))!.Activo);
        }

        Assert.Empty(await Rfcs(empresaA));
        Assert.True((await Guardar(empresaA, Crear.Cliente())).EsExito);
        Assert.Single(await Rfcs(empresaA));
    }

    [Fact]
    public async Task Todos_los_datos_se_guardan()
    {
        var cliente = Crear.Cliente("ABCD010101AB1", "José Ñandú", "jose@correo.mx", "8112345678", "Pepe");
        await Guardar(empresaA, cliente);

        await using var db = Contexto(empresaA);
        var leido = (await new ClientesRepositorioEf(db).ObtenerAsync(cliente.Id, default))!;

        Assert.Equal(
            ("Pepe", "ABCD010101AB1", "José Ñandú", "612", "64000", "G03", "jose@correo.mx", "8112345678", true),
            (leido.Nombre, leido.Rfc!.Valor, leido.NombreFiscal, leido.RegimenFiscal, leido.CodigoPostal, leido.UsoCfdi,
                leido.Correo!.Valor, leido.Telefono, leido.Activo));
        Assert.Equal(cliente.Fiscales, leido.Fiscales);
        Assert.Equal(Crear.Direccion(), leido.Fiscales!.Domicilio);
    }

    [Fact]
    public async Task RF_COM_01_la_base_no_admite_el_domicilio_fiscal_a_medias_ni_sin_datos_fiscales()
    {
        var (cliente, prospecto) = (Crear.Cliente(), Crear.SinDatosFiscales());
        await Guardar(empresaA, cliente, prospecto);

        await using var db = Contexto(empresaA);
        var aMedias = await Assert.ThrowsAsync<PostgresException>(() => db.Clientes.Where(c => c.Id == cliente.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.DomicilioColonia, (string?)null)));
        var sinFiscales = await Assert.ThrowsAsync<PostgresException>(() => db.Clientes.Where(c => c.Id == prospecto.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.DomicilioNumeroInterior, "4B")));

        Assert.Equal("ck_clientes_domicilio_fiscal_completo", aMedias.ConstraintName);
        Assert.Equal("ck_clientes_domicilio_fiscal_completo", sinFiscales.ConstraintName);
    }

    /// <summary>Agrega las direcciones al cliente guardado, como lo hace el caso de uso.</summary>
    private static async Task<IReadOnlyList<DireccionDeCliente>> AgregarDirecciones(
        Guid empresaId, Guid clienteId, params string[] nombres)
    {
        await using var db = Contexto(empresaId);
        var repositorio = new ClientesRepositorioEf(db);
        var cliente = (await repositorio.ObtenerActivoParaCambiarAsync(clienteId, default))!;
        var nuevas = nombres.Select(n => cliente.AgregarDireccion(Crear.DatosDeDireccion(n))).ToList();
        nuevas.ForEach(repositorio.AgregarDireccion);
        Assert.True((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default)).EsExito);
        return nuevas;
    }

    [Fact]
    public async Task RF_COM_07_las_direcciones_se_guardan_con_el_cliente_y_la_predeterminada()
    {
        var cliente = Crear.Cliente();
        await Guardar(empresaA, cliente);
        var nuevas = await AgregarDirecciones(empresaA, cliente.Id, "Bodega", "Obra");

        await using (var db = Contexto(empresaA))
        {
            var repositorio = new ClientesRepositorioEf(db);
            var leido = (await repositorio.ObtenerActivoParaCambiarAsync(cliente.Id, default))!;
            Assert.Equal(nuevas[0].Id, leido.DireccionPredeterminadaId);
            Assert.Equal(["Bodega", "Obra"], leido.DireccionesActivas.Select(d => d.Nombre));
            Assert.Equal(Crear.Direccion(), leido.Direcciones[0].Direccion);
            leido.DesactivarDireccion(leido.DireccionActiva(nuevas[0].Id)!);
            Assert.True((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default)).EsExito);
        }

        await using (var db = Contexto(empresaA))
        {
            var leido = (await new ClientesRepositorioEf(db).ObtenerAsync(cliente.Id, default))!;
            Assert.Equal(nuevas[1].Id, leido.DireccionPredeterminadaId);
            Assert.Equal([nuevas[1].Id], leido.DireccionesActivas.Select(d => d.Id));
            Assert.Equal(2, leido.Direcciones.Count);
        }
    }

    [Fact]
    public async Task RF_COM_07_las_direcciones_de_una_empresa_no_se_ven_ni_se_cambian_desde_otra()
    {
        var (deA, deB) = (Crear.Cliente(), Crear.Cliente());
        await Guardar(empresaA, deA);
        await Guardar(empresaB, deB);
        var deEmpresaA = (await AgregarDirecciones(empresaA, deA.Id, "Bodega"))[0];
        await AgregarDirecciones(empresaB, deB.Id, "Obra");

        await using var db = Contexto(empresaB);
        var direcciones = db.Set<DireccionDeCliente>();

        Assert.Equal(["Obra"], await direcciones.Select(d => d.Nombre).ToListAsync());
        Assert.Equal(0, await direcciones.Where(d => d.Id == deEmpresaA.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.Activa, false)));
        var borrar = await Assert.ThrowsAsync<PostgresException>(() => direcciones.ExecuteDeleteAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, borrar.SqlState);

        var ajena = deB.AgregarDireccion(Crear.DatosDeDireccion("Ajena"));
        ajena.AsignarEmpresa(empresaA);
        direcciones.Add(ajena);
        var insertar = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(
            PostgresErrorCodes.InsufficientPrivilege, Assert.IsType<PostgresException>(insertar.InnerException).SqlState);
        await using var sinEmpresa = Contexto(null);
        Assert.Empty(await sinEmpresa.Set<DireccionDeCliente>().ToListAsync());
    }

    [Fact]
    public async Task RF_COM_07_la_base_exige_al_menos_un_uso()
    {
        var cliente = Crear.Cliente();
        await Guardar(empresaA, cliente);
        var bodega = (await AgregarDirecciones(empresaA, cliente.Id, "Bodega"))[0];

        await using var db = Contexto(empresaA);
        var ex = await Assert.ThrowsAsync<PostgresException>(() => db.Set<DireccionDeCliente>()
            .Where(d => d.Id == bodega.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.ParaEntrega, false)));

        Assert.Equal("ck_direcciones_de_cliente_con_uso", ex.ConstraintName);
    }

    [Fact]
    public async Task RF_COM_01_puede_haber_varios_clientes_sin_datos_fiscales()
    {
        var uno = Crear.SinDatosFiscales("Prospecto Uno");
        Assert.True((await Guardar(empresaA, uno, Crear.SinDatosFiscales("Prospecto Dos"))).EsExito);

        Assert.Equal(["Prospecto Dos", "Prospecto Uno"], (await Rfcs(empresaA, "prospecto")).Order());
        await using var db = Contexto(empresaA);
        Assert.Null((await new ClientesRepositorioEf(db).ObtenerAsync(uno.Id, default))!.Fiscales);
    }

    [Fact]
    public async Task RF_COM_01_la_base_no_admite_datos_fiscales_a_medias()
    {
        var cliente = Crear.Cliente();
        await Guardar(empresaA, cliente);

        await using var db = Contexto(empresaA);
        var ex = await Assert.ThrowsAsync<PostgresException>(() => db.Clientes.Where(c => c.Id == cliente.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.CodigoPostal, (string?)null)));

        Assert.Equal("ck_clientes_datos_fiscales_completos", ex.ConstraintName);
    }

    [Fact]
    public async Task Busca_por_rfc_o_nombre_sin_acentos_y_con_texto_literal()
    {
        await Guardar(
            empresaA,
            Crear.Cliente("ABC010101AB1", "Construcción del Norte"),
            Crear.Cliente("XYZ010101AB1", @"Norte 100% \ Acero"));

        // Dados de alta en el mismo milisegundo, su orden no está definido.
        Assert.Equal(["ABC010101AB1", "XYZ010101AB1"], (await Rfcs(empresaA, "norte")).Order());
        Assert.Equal(["ABC010101AB1"], await Rfcs(empresaA, "NORTE construccion"));
        Assert.Equal(["XYZ010101AB1"], await Rfcs(empresaA, "xyz01"));
        Assert.Equal(["XYZ010101AB1"], await Rfcs(empresaA, "%"));
        Assert.Equal(["XYZ010101AB1"], await Rfcs(empresaA, @"\"));
        Assert.Empty(await Rfcs(empresaA, "nada"));
    }

    [Fact]
    public async Task Pagina_en_orden_de_alta()
    {
        var (uno, dos) = (Crear.Cliente("XYZ010101AB1"), Crear.Cliente("ABC010101AB1"));
        await Guardar(empresaA, uno);
        await Guardar(empresaA, dos);
        var orden = new[] { uno, dos }.OrderBy(c => c.Id).Select(c => c.Rfc!.Valor).ToList();

        Assert.Equal(orden, await Rfcs(empresaA));
        Assert.Equal(
            orden[1..], await Rfcs(empresaA, cursor: CursorDePagina.Codificar(new[] { uno.Id, dos.Id }.Min()), limite: 1));
    }
}
