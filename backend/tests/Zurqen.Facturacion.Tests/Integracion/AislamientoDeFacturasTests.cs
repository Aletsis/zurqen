using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Infraestructura.Datos;
using Zurqen.Facturacion.Infraestructura.Facturas;
using Zurqen.Facturacion.Tests.Soporte;
using Zurqen.Fiscal.Contratos.Impuestos;

namespace Zurqen.Facturacion.Tests.Integracion;

/// <summary>
/// RF-FAC-01 y RNF-SEG-02: las facturas de una empresa, sus partidas y sus impuestos no se ven ni se cambian desde otra.
/// Contra PostgreSQL real con el rol de la app: con zurqen_owner, una fuga quedaría oculta.
/// </summary>
public sealed class AislamientoDeFacturasTests
{
    private static readonly string Cadena =
        Environment.GetEnvironmentVariable("ZURQEN_TEST_CS")
        ?? "Host=localhost;Database=zurqen_test;Username=zurqen_app;Password=zurqen_app_dev";

    private readonly Guid empresaA = Guid.CreateVersion7();
    private readonly Guid empresaB = Guid.CreateVersion7();

    public static TheoryData<string> Tablas => ["facturas", "partidas_de_factura", "impuestos_de_partida"];

    public static TheoryData<string> TodasLasTablas => ["facturas", "partidas_de_factura", "impuestos_de_partida", "comprobantes", "timbres"];

    private static FacturacionDbContext Contexto(Guid? empresaId)
    {
        var empresa = new EmpresaActual();
        if (empresaId is { } id)
        {
            empresa.Establecer(id);
        }

        return new FacturacionDbContext(FacturacionDbContext.Opciones(Cadena, empresa));
    }

    private static async Task Guardar(FacturacionDbContext db) =>
        Assert.True((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default)).EsExito);

    private static async Task<Factura> Guardada(Guid empresaId, Factura? factura = null)
    {
        factura ??= Crear.Factura();
        await using var db = Contexto(empresaId);
        new FacturasRepositorioEf(db).Agregar(factura);
        await Guardar(db);
        return factura;
    }

    private static async Task<Factura?> Leer(Guid? empresaId, Guid id)
    {
        await using var db = Contexto(empresaId);
        return await new FacturasRepositorioEf(db).ObtenerAsync(id, default);
    }

    private static async Task<IReadOnlyList<string>> Listar(
        Guid? empresaId, string? buscar = null, Guid? despuesDe = null, int? limite = null)
    {
        await using var db = Contexto(empresaId);
        var cursor = despuesDe is { } id ? CursorDePagina.Codificar(id) : null;
        var leidas = await new FacturasRepositorioEf(db).ListarAsync(
            TextoDeBusqueda.Palabras(buscar), false, SolicitudDePagina.Crear(cursor, limite).Valor, default);
        return [.. leidas.Select(f => f.NombreDelCliente)];
    }

    /// <summary>El nombre de la tabla sale de <see cref="Tablas"/>, nunca de fuera.</summary>
    private static async Task<int> Ejecutar(Guid? empresaId, string sql)
    {
        await using var db = Contexto(empresaId);
        await db.Database.OpenConnectionAsync();
        await using var comando = db.Database.GetDbConnection().CreateCommand();
        comando.CommandText = sql;
        return Convert.ToInt32(await comando.ExecuteScalarAsync());
    }

    [Fact]
    public async Task Una_factura_se_lee_como_se_guardo()
    {
        var factura = await Guardada(empresaA, Crear.Factura(
            null,
            Crear.Producto("Laptop", 1234.567891m),
            Crear.Producto("Libro", 100m, Crear.IvaExento),
            Crear.Producto("Honorarios", 500m, Crear.Iva16, Crear.RetencionDeIsr, Crear.RetencionDeIva)));

        var leida = (await Leer(empresaA, factura.Id))!;

        Assert.Equal((empresaA, EstadoDeFactura.Borrador), (leida.EmpresaId, leida.Estado));
        Assert.Equal(factura.Cliente, leida.Cliente);
        Assert.Equal(
            (factura.SucursalId, factura.SerieId, "G03", "PUE", "03"),
            (leida.SucursalId, leida.SerieId, leida.UsoCfdi, leida.MetodoPago, leida.FormaPago));
        Assert.False(leida.RetencionDeIsrQuitada);
        Assert.Equal(factura.Partidas.Select(p => p.Producto), leida.Partidas.Select(p => p.Producto));
        Assert.Equal([1234.567891m, 100m, 500m], leida.Partidas.Select(p => p.ValorUnitario));
        Assert.Equivalent(factura.Documento, leida.Documento, strict: true);
        Assert.All(leida.Partidas.SelectMany(p => p.Impuestos), i => Assert.Equal(empresaA, i.EmpresaId));
    }

    [Fact]
    public async Task RF_FAC_12_los_descuentos_se_leen_como_se_guardaron()
    {
        var factura = await Guardada(empresaA, Zurqen.Facturacion.Dominio.Facturas.Factura.Crear(Crear.DatosConDescuentos()));

        var leida = (await Leer(empresaA, factura.Id))!;

        Assert.Equal((new DescuentoPorCalcular(TipoDeDescuento.Importe, 50m), 150m), (leida.DescuentoDelTotal, leida.Descuento));
        Assert.Equal([new DescuentoPorCalcular(TipoDeDescuento.Porcentaje, 10m), null], leida.Partidas.Select(p => p.DescuentoPropio));
        Assert.Equal([145m, 5m], leida.Partidas.Select(p => p.Descuento));
        Assert.Equivalent(factura.Documento, leida.Documento, strict: true);
    }

    [Fact]
    public async Task RF_FIS_03_guarda_que_se_quito_la_retencion_de_ISR()
    {
        var factura = await Guardada(
            empresaA, Zurqen.Facturacion.Dominio.Facturas.Factura.Crear(Crear.Datos() with { RetencionDeIsrQuitada = true }));

        Assert.True((await Leer(empresaA, factura.Id))!.RetencionDeIsrQuitada);
    }

    [Fact]
    public async Task Cada_empresa_ve_solo_sus_facturas()
    {
        var deA = await Guardada(empresaA, Crear.Factura(Crear.Cliente("De A")));
        var deB = await Guardada(empresaB, Crear.Factura(Crear.Cliente("De B")));

        Assert.Equal(["De A"], await Listar(empresaA));
        Assert.Equal(["De B"], await Listar(empresaB));
        Assert.Empty(await Listar(null));
        Assert.NotNull(await Leer(empresaA, deA.Id));
        Assert.Null(await Leer(empresaA, deB.Id));
        await using var db = Contexto(empresaA);
        Assert.Null(await new FacturasRepositorioEf(db).ObtenerParaCambiarAsync(deB.Id, default));
    }

    [Theory]
    [MemberData(nameof(Tablas))]
    public async Task Cada_tabla_esconde_y_protege_las_filas_de_otra_empresa(string tabla)
    {
        await Guardada(empresaA);

        Assert.Equal(1, await Ejecutar(empresaA, $"SELECT count(*) FROM facturacion.{tabla}"));
        Assert.Equal(0, await Ejecutar(empresaB, $"SELECT count(*) FROM facturacion.{tabla}"));
        Assert.Equal(0, await Ejecutar(null, $"SELECT count(*) FROM facturacion.{tabla}"));
        Assert.Equal(0, await Ejecutar(
            empresaB, $"WITH c AS (UPDATE facturacion.{tabla} SET creado_en = now() RETURNING 1) SELECT count(*) FROM c"));
        Assert.Equal(0, await Ejecutar(
            empresaB, $"WITH c AS (DELETE FROM facturacion.{tabla} RETURNING 1) SELECT count(*) FROM c"));
        Assert.Equal(1, await Ejecutar(empresaA, $"SELECT count(*) FROM facturacion.{tabla}"));
        // Ni pasarle una fila propia a otra empresa.
        var error = await Assert.ThrowsAsync<PostgresException>(() => Ejecutar(
            empresaA, $"UPDATE facturacion.{tabla} SET empresa_id = '{empresaB}' RETURNING 1"));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }

    [Theory]
    [MemberData(nameof(TodasLasTablas))]
    public async Task RLS_tambien_aplica_al_dueno_de_la_tabla(string tabla) =>
        Assert.Equal(1, await Ejecutar(null, $"""
            SELECT count(*) FROM pg_class
            WHERE oid = 'facturacion.{tabla}'::regclass AND relrowsecurity AND relforcerowsecurity
            """));

    [Fact]
    public async Task No_se_puede_crear_una_factura_en_otra_empresa()
    {
        var ajena = Crear.Factura();
        ajena.AsignarEmpresa(empresaB);
        await using var db = Contexto(empresaA);
        db.Facturas.Add(ajena);

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Fact]
    public async Task Al_editar_se_reemplazan_las_partidas_y_no_quedan_las_anteriores()
    {
        var factura = await Guardada(empresaA, Crear.Factura(null, Crear.Producto("Laptop"), Crear.Producto("Mouse")));

        await using (var db = Contexto(empresaA))
        {
            var guardada = (await new FacturasRepositorioEf(db).ObtenerParaCambiarAsync(factura.Id, default))!;
            guardada.Editar(Crear.Datos(
                Crear.Cliente("Otro"), Crear.Producto("Teclado", 10m), Crear.Producto("Cable", 5m), Crear.Producto("Bocina", 1m)));
            await Guardar(db);
        }

        var leida = (await Leer(empresaA, factura.Id))!;
        Assert.Equal(["Teclado", "Cable", "Bocina"], leida.Partidas.Select(p => p.Descripcion));
        Assert.Equal(("Otro", 18.56m), (leida.NombreDelCliente, leida.Total));
        Assert.Equal(3, await Ejecutar(empresaA, "SELECT count(*) FROM facturacion.partidas_de_factura"));
        Assert.Equal(3, await Ejecutar(empresaA, "SELECT count(*) FROM facturacion.impuestos_de_partida"));
    }

    [Fact]
    public async Task Quien_edita_la_misma_factura_espera_a_que_termine_la_otra_edicion()
    {
        var factura = await Guardada(empresaA);
        await using var primera = Contexto(empresaA);
        await using var segunda = Contexto(empresaA);
        var enPrimera = (await new FacturasRepositorioEf(primera).ObtenerParaCambiarAsync(factura.Id, default))!;

        var espera = new FacturasRepositorioEf(segunda).ObtenerParaCambiarAsync(factura.Id, default);
        await Task.Delay(200);
        Assert.False(espera.IsCompleted);
        enPrimera.Editar(Crear.Datos(Crear.Cliente("Primera")));
        await Guardar(primera);

        var enSegunda = (await espera)!;
        Assert.Equal("Primera", enSegunda.NombreDelCliente);
        enSegunda.Editar(Crear.Datos(Crear.Cliente("Segunda")));
        await Guardar(segunda);
        Assert.Equal(["Segunda"], await Listar(empresaA));
        Assert.Equal(1, await Ejecutar(empresaA, "SELECT count(*) FROM facturacion.partidas_de_factura"));
    }

    [Fact]
    public async Task Un_borrador_se_elimina_con_sus_partidas()
    {
        var factura = await Guardada(empresaA);

        await using (var db = Contexto(empresaA))
        {
            var repositorio = new FacturasRepositorioEf(db);
            repositorio.Eliminar((await repositorio.ObtenerParaCambiarAsync(factura.Id, default))!);
            await Guardar(db);
        }

        Assert.Null(await Leer(empresaA, factura.Id));
        Assert.Equal(0, await Ejecutar(empresaA, "SELECT count(*) FROM facturacion.partidas_de_factura"));
        Assert.Equal(0, await Ejecutar(empresaA, "SELECT count(*) FROM facturacion.impuestos_de_partida"));
    }

    [Fact]
    public async Task RF_FAC_02_la_emision_y_su_XML_se_leen_como_se_guardaron_y_solo_en_su_empresa()
    {
        var (factura, xml) = await Emitida(empresaA);

        var leida = (await Leer(empresaA, factura.Id))!;
        Assert.Equal((EstadoDeFactura.PorTimbrar, factura.Emision), (leida.Estado, leida.Emision));
        Assert.Equal(["Aceros"], await Listar(empresaA, "f12"));
        await using (var db = Contexto(empresaA))
        {
            var comprobante = await db.Comprobantes.SingleAsync();
            Assert.Equal(
                (factura.Id, "30001000000500003416", empresaA),
                (comprobante.FacturaId, comprobante.NumeroDeCertificado, comprobante.EmpresaId));
            Assert.Equal(xml, comprobante.Xml);
        }

        Assert.Equal(0, await Ejecutar(empresaB, "SELECT count(*) FROM facturacion.comprobantes"));
        Assert.Equal(0, await Ejecutar(null, "SELECT count(*) FROM facturacion.comprobantes"));
        await using var ajeno = Contexto(empresaB);
        var comprobanteAjeno = Comprobante.Crear(factura.Id, 2, "30001000000500003416", xml);
        comprobanteAjeno.AsignarEmpresa(empresaA);
        ajeno.Comprobantes.Add(comprobanteAjeno);
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => ajeno.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Theory]
    [InlineData("UPDATE facturacion.comprobantes SET xml = '' RETURNING 1")]
    [InlineData("DELETE FROM facturacion.comprobantes RETURNING 1")]
    public async Task Lo_sellado_no_se_cambia_ni_se_borra(string sql)
    {
        await Emitida(empresaA);

        var error = await Assert.ThrowsAsync<PostgresException>(() => Ejecutar(empresaA, sql));

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }

    [Fact]
    public async Task Una_factura_con_su_XML_no_se_borra_y_un_folio_no_se_repite_en_su_serie()
    {
        var (factura, _) = await Emitida(empresaA);
        var borrador = await Guardada(empresaA);

        var borrado = await Assert.ThrowsAsync<PostgresException>(() => Ejecutar(
            empresaA, $"DELETE FROM facturacion.facturas WHERE id = '{factura.Id}' RETURNING 1"));
        var repetido = await Assert.ThrowsAsync<PostgresException>(() => Ejecutar(empresaA, $"""
            UPDATE facturacion.facturas SET estado = 'PorTimbrar', serie_id = '{factura.SerieId}', prefijo_de_serie = 'F',
                folio = 12, fecha_de_expedicion = now(), lugar_de_expedicion = '64000', clave_de_emision = 'otra'
            WHERE id = '{borrador.Id}' RETURNING 1
            """));

        Assert.Equal("fk_comprobantes_facturas_factura_id", borrado.ConstraintName);
        Assert.Equal("ix_facturas_empresa_id_serie_id_folio", repetido.ConstraintName);
    }

    private static async Task<(Factura Factura, byte[] Xml)> Emitida(Guid empresaId)
    {
        var factura = await Guardada(empresaId);
        byte[] xml = [.. "<ñ/>"u8];
        await using var db = Contexto(empresaId);
        var repositorio = new FacturasRepositorioEf(db);
        var guardada = (await repositorio.ObtenerParaCambiarAsync(factura.Id, default))!;
        var cuenta = Crear.Cuenta(empresaId: empresaId);
        db.CuentasDePac.Add(cuenta);
        guardada.Emitir(Crear.Emision(), cuenta.Id, Crear.Ahora);
        repositorio.Agregar(Comprobante.Crear(factura.Id, 1, "30001000000500003416", xml));
        await Guardar(db);
        return (guardada, xml);
    }

    [Fact]
    public async Task Lista_de_la_mas_reciente_a_la_mas_antigua_y_busca_por_cliente()
    {
        var facturas = new List<Factura>();
        foreach (var nombre in new[] { "Ferretería", "Papelería", "Farmacia" })
        {
            facturas.Add(await Guardada(empresaA, Crear.Factura(Crear.Cliente(nombre))));
            await Task.Delay(2);
        }

        Assert.Equal(["Farmacia", "Papelería", "Ferretería"], await Listar(empresaA));
        // Un elemento de más dice que hay otra página.
        Assert.Equal(["Farmacia", "Papelería"], await Listar(empresaA, limite: 1));
        Assert.Equal(["Ferretería"], await Listar(empresaA, despuesDe: facturas[1].Id));
        Assert.Equal(["Papelería"], await Listar(empresaA, "papeleria xyz010101ab1"));
        Assert.Equal(3, (await Listar(empresaA, "aceros norte")).Count);
        Assert.Empty(await Listar(empresaA, "papeleria farmacia"));
    }

    [Theory]
    [InlineData("rfc = NULL", "ck_facturas_receptor_completo")]
    [InlineData("origen_modulo = 'comercial'", "ck_facturas_origen_completo")]
    [InlineData("total = total + 0.01", "ck_facturas_total")]
    [InlineData("folio = 1", "ck_facturas_emision_completa")]
    [InlineData("tipo_de_descuento = 'Importe'", "ck_facturas_descuento")]
    [InlineData("descuento = subtotal, total = total - subtotal", "ck_facturas_descuento")]
    [InlineData("estado = 'PorTimbrar'", "ck_facturas_emision_completa")]
    public async Task La_base_rechaza_una_factura_incompleta_o_que_no_suma(string cambio, string restriccion)
    {
        await Guardada(empresaA);

        var error = await Assert.ThrowsAsync<PostgresException>(() => Ejecutar(
            empresaA, $"UPDATE facturacion.facturas SET {cambio} RETURNING 1"));

        Assert.Equal(restriccion, error.ConstraintName);
    }
}
