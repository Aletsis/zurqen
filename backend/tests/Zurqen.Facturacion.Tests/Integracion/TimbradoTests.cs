using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Facturacion.Aplicacion.Archivos;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Aplicacion.Timbrado;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Infraestructura.Archivos;
using Zurqen.Facturacion.Infraestructura.Datos;
using Zurqen.Facturacion.Infraestructura.Facturas;
using Zurqen.Facturacion.Infraestructura.Pac;
using Zurqen.Facturacion.Infraestructura.Pac.Facturama;
using Zurqen.Facturacion.Infraestructura.Pac.SwSapien;
using Zurqen.Facturacion.Infraestructura.Timbrado;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Integracion;

/// <summary>RF-FAC-03 a RF-FAC-05: el timbrado contra PostgreSQL real, con dos Workers y con el rol de la app.</summary>
public sealed class TimbradoTests
{
    private static readonly string Cadena =
        Environment.GetEnvironmentVariable("ZURQEN_TEST_CS")
        ?? "Host=localhost;Database=zurqen_test;Username=zurqen_app;Password=zurqen_app_dev";

    private readonly Guid empresa = Guid.CreateVersion7();
    private readonly ArchivosEnMemoria archivos = new();
    private readonly PacSimulado pac = new(TimeProvider.System);
    private readonly DateTimeOffset ahora = Crear.Ahora;

    private static EmpresaActual Activa(Guid id)
    {
        var activa = new EmpresaActual();
        activa.Establecer(id);
        return activa;
    }

    private FacturacionDbContext Contexto(Guid? id = null) =>
        new(FacturacionDbContext.Opciones(Cadena, Activa(id ?? empresa)));

    private static async Task Guardar(FacturacionDbContext db) =>
        Assert.True((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default)).EsExito);

    private async Task<CuentaDePac> Cuenta(string secreto = "x", string proveedor = "Simulado")
    {
        var cuenta = Crear.Cuenta(secreto, proveedor, empresaId: empresa);
        await using var db = Contexto();
        db.CuentasDePac.Add(cuenta);
        await Guardar(db);
        return cuenta;
    }

    private async Task<Guid> Emitida(CuentaDePac cuenta, long folio, DateTimeOffset? emitidaEn = null)
    {
        var factura = Crear.Factura();
        factura.Emitir(Crear.Emision(folio), cuenta.Id, emitidaEn ?? ahora);
        await using var db = Contexto();
        db.Facturas.Add(factura);
        db.Comprobantes.Add(Comprobante.Crear(factura.Id, 1, "30001000000500003416", Crear.Xml($"{folio:0000}")));
        await Guardar(db);
        return factura.Id;
    }

    private async Task Cambiar(Guid id, Action<Factura> cambio)
    {
        await using var db = Contexto();
        cambio((await new FacturasRepositorioEf(db).ObtenerParaCambiarAsync(id, default))!);
        await Guardar(db);
    }

    private async Task<Factura> Leer(Guid id)
    {
        await using var db = Contexto();
        return (await new FacturasRepositorioEf(db).ObtenerAsync(id, default))!;
    }

    private async Task Correr(DateTimeOffset? en = null, IProveedorTimbrado? con = null)
    {
        await using var db = Contexto();
        await new TimbrarPendientes(
            new TimbradoRepositorioEf(db),
            Proveedores.De("Development", false, con ?? pac),
            new CredencialesDelPac(new CifradorFalso(), Activa(empresa)),
            new ArchivosDeFactura(
                new FacturasRepositorioEf(db), archivos, new CatalogosFalsos(), new PdfDeFactura(NullLogger<PdfDeFactura>.Instance)),
            new BitacoraEnMemoria(),
            new UnidadDeTrabajoEf(db.Transaccion),
            new RelojFijo(en ?? ahora),
            NullLogger<TimbrarPendientes>.Instance).EjecutarAsync(default);
    }

    private async Task<Guid?> Tomar(DateTimeOffset en, Guid? de = null)
    {
        await using var db = Contexto(de);
        return (await new TimbradoRepositorioEf(db).TomarSiguienteAsync(en, default))?.Factura.Id;
    }

    [Fact]
    public async Task Con_dos_Workers_a_la_vez_cada_factura_recibe_un_solo_timbre()
    {
        var cuenta = await Cuenta();
        var ids = new List<Guid>();
        for (var folio = 1; folio <= 8; folio++)
        {
            ids.Add(await Emitida(cuenta, folio));
        }

        await Task.WhenAll(Correr(), Correr());

        await using var db = Contexto();
        var timbres = await db.Timbres.ToListAsync();
        Assert.Equal(ids.Order(), timbres.Select(t => t.FacturaId).Order());
        Assert.Equal(8, timbres.Select(t => t.Uuid).Distinct().Count());
        Assert.All(await db.Facturas.ToListAsync(), f => Assert.Equal((EstadoDeFactura.Timbrada, 1), (f.Estado, f.Intentos)));
        var timbre = (await new FacturasRepositorioEf(db).ObtenerTimbreAsync(ids[0], default))!;
        Assert.Equal(timbres.Single(t => t.FacturaId == ids[0]).Uuid, timbre.Uuid);
        Assert.Null(await new FacturasRepositorioEf(db).ObtenerTimbreAsync(Guid.CreateVersion7(), default));
    }

    [Fact]
    public async Task Si_se_pierde_la_respuesta_el_reintento_recupera_el_timbre()
    {
        var id = await Emitida(await Cuenta(PacSimulado.PierdeLaRespuesta), 1);

        await Correr();
        Assert.Equal((EstadoDeFactura.PorTimbrar, 1), ((await Leer(id)).Estado, (await Leer(id)).Intentos));
        await Correr(ahora.AddSeconds(29));
        Assert.Equal(1, (await Leer(id)).Intentos);
        await Correr(ahora.AddSeconds(30));

        Assert.Equal((EstadoDeFactura.Timbrada, 2), ((await Leer(id)).Estado, (await Leer(id)).Intentos));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RF_FAC_06_al_timbrar_quedan_su_XML_y_su_PDF_y_otra_empresa_no_los_ve(bool observaciones)
    {
        var cuenta = await Cuenta();
        var factura = Factura.Crear(Crear.Datos() with
        {
            Condiciones = CondicionesDeFactura.Crear("G03", "PUE", "03", "Urgente").Valor,
        });
        factura.Emitir(Crear.Emision(), cuenta.Id, ahora);
        var cfdi = XmlDelCfdi.Generar(factura, Crear.Emisor);
        foreach (var (atributo, valor) in new[] { ("NoCertificado", "30001000000500003416"), ("Sello", "U0VMTE8=") })
        {
            cfdi.Root!.SetAttributeValue(atributo, valor);
        }

        await using (var db = Contexto())
        {
            db.Facturas.Add(factura);
            db.Comprobantes.Add(Comprobante.Crear(
                factura.Id, 1, "30001000000500003416", System.Text.Encoding.UTF8.GetBytes(cfdi.ToString()),
                new ImpresionDelComprobante("facturas/logotipos/a.png", observaciones, "Gracias.")));
            await Guardar(db);
            // Todavía no hay timbre.
            Assert.Null(await new FacturasRepositorioEf(db).ObtenerTimbradaAsync(factura.Id, default));
        }

        await Correr();

        await using var lectura = Contexto();
        var timbre = await lectura.Timbres.SingleAsync();
        var timbrada = (await new FacturasRepositorioEf(lectura).ObtenerTimbradaAsync(factura.Id, default))!;
        Assert.Equal(
            ("F12", new DateTime(2026, 12, 31, 23, 5, 9), timbre.Uuid, AmbienteDelPac.Pruebas, "facturas/logotipos/a.png"),
            (timbrada.Folio, timbrada.Fecha, timbrada.Uuid, timbrada.Ambiente, timbrada.Logotipo));
        Assert.Equal((observaciones ? "Urgente" : null, "Gracias."), (timbrada.Observaciones, timbrada.Textos));
        Assert.Equal(timbre.Xml, archivos.Guardados[$"facturas/2026/12/{timbre.Uuid}.xml"]);
        Assert.Equal("%PDF"u8.ToArray(), archivos.Guardados[$"facturas/2026/12/{timbre.Uuid}.pdf"][..4]);

        await using var ajena = Contexto(Guid.CreateVersion7());
        Assert.Null(await new FacturasRepositorioEf(ajena).ObtenerTimbradaAsync(factura.Id, default));
    }

    [Theory]
    [InlineData(PacSimulado.Rechaza, EstadoDeFactura.Rechazada, 0)]
    [InlineData(PacSimulado.NoContesta, EstadoDeFactura.PorTimbrar, 0)]
    [InlineData(PacSimulado.SinTimbres, EstadoDeFactura.PorTimbrar, 1)]
    public async Task La_respuesta_se_usa_aunque_el_reloj_sea_mas_fino_que_PostgreSQL(
        string secreto, EstadoDeFactura estado, int detenidas)
    {
        var id = await Emitida(await Cuenta(secreto), 1);

        // El reloj de Linux da décimas de microsegundo y PostgreSQL guarda microsegundos.
        await Correr(ahora.AddTicks(7));

        var factura = await Leer(id);
        Assert.Equal((estado, null), (factura.Estado, factura.IntentoEnCursoHasta));
        await using var db = Contexto();
        Assert.Equal(detenidas, await db.CuentasDePac.CountAsync(c => c.PausadaEn != null));
    }

    [Fact]
    public async Task Con_un_PAC_que_sella_se_manda_la_solicitud_guardada_una_sola_vez()
    {
        var servidor = new FacturamaDeMentira { PierdeLaRespuesta = true };
        var facturama = new PacFacturama(servidor);
        var cuenta = Crear.Cuenta(proveedor: "Facturama", empresaId: empresa);
        var factura = Crear.Factura();
        factura.Emitir(Crear.Emision(), cuenta.Id, ahora);
        var cfdi = XmlDelCfdi.Generar(factura, Crear.Emisor);
        servidor.Esperado = new CfdiParaElPac(System.Text.Encoding.UTF8.GetBytes(cfdi.ToString()), facturama.Solicitud(cfdi));
        await using (var db = Contexto())
        {
            db.CuentasDePac.Add(cuenta);
            db.Facturas.Add(factura);
            db.Comprobantes.Add(Comprobante.SinSello(factura.Id, 1, servidor.Esperado.Xml, servidor.Esperado.Solicitud!));
            await Guardar(db);
        }

        await Correr(con: facturama);
        Assert.Equal((EstadoDeFactura.PorTimbrar, "Facturama no contestó."), ((await Leer(factura.Id)).Estado, (await Leer(factura.Id)).MensajeDelPac));
        await Correr(ahora.AddSeconds(30), facturama);

        Assert.Equal(EstadoDeFactura.Timbrada, (await Leer(factura.Id)).Estado);
        Assert.Single(servidor.Peticiones, p => p.Metodo == "POST");
        await using var lectura = Contexto();
        Assert.Equal(servidor.Xmls["id-1"], (await lectura.Timbres.SingleAsync()).Xml);
    }

    [Fact]
    public async Task RF_FAC_04_si_se_pierde_la_respuesta_de_SW_Sapien_queda_un_solo_timbre()
    {
        var servidor = new SwDeMentira { PierdeLaRespuesta = true };
        var sw = new PacSwSapien(servidor, new RelojFijo(ahora));
        var id = await Emitida(await Cuenta(SwDeMentira.Token, "SwSapien"), 1);

        await Correr(con: sw);
        Assert.Equal((EstadoDeFactura.PorTimbrar, "SW Sapien no contestó."), ((await Leer(id)).Estado, (await Leer(id)).MensajeDelPac));
        await Correr(ahora.AddSeconds(30), sw);

        Assert.Equal((EstadoDeFactura.Timbrada, 1), ((await Leer(id)).Estado, servidor.Timbrados));
        await using var db = Contexto();
        Assert.Single(await db.Timbres.ToListAsync());
    }

    [Fact]
    public async Task Una_vencida_que_SW_Sapien_no_confirma_no_se_puede_volver_a_emitir()
    {
        var servidor = new SwDeMentira { EnLugar = _ => SwDeMentira.Error("304 - El CSD del Emisor ha sido revocado.") };
        var id = await Emitida(await Cuenta(SwDeMentira.Token, "SwSapien"), 1, ahora.AddHours(-73));

        await Correr(con: new PacSwSapien(servidor, new RelojFijo(ahora)));

        var factura = await Leer(id);
        Assert.Equal((EstadoDeFactura.Vencida, true, false), (factura.Estado, factura.EsperaAlPac, factura.SePuedeCambiar));
        Assert.StartsWith("SW Sapien no pudo confirmar si timbró esta factura.", factura.MensajeDelPac);
    }

    [Fact]
    public async Task Un_CFDI_que_el_PAC_sello_con_otros_datos_no_se_guarda_y_se_dice_en_que_cambia()
    {
        var servidor = new FacturamaDeMentira { AlSellar = c => c.SetAttributeValue("Total", "1.00") };
        var facturama = new PacFacturama(servidor);
        var cuenta = Crear.Cuenta(proveedor: "Facturama", empresaId: empresa);
        var factura = Crear.Factura();
        factura.Emitir(Crear.Emision(), cuenta.Id, ahora);
        var cfdi = XmlDelCfdi.Generar(factura, Crear.Emisor);
        servidor.Esperado = new CfdiParaElPac(System.Text.Encoding.UTF8.GetBytes(cfdi.ToString()), facturama.Solicitud(cfdi));
        await using (var db = Contexto())
        {
            db.CuentasDePac.Add(cuenta);
            db.Facturas.Add(factura);
            db.Comprobantes.Add(Comprobante.SinSello(factura.Id, 1, servidor.Esperado.Xml, servidor.Esperado.Solicitud!));
            await Guardar(db);
        }

        await Correr(con: facturama);

        var leida = await Leer(factura.Id);
        Assert.Equal(
            (EstadoDeFactura.PorTimbrar, "El CFDI que timbró el PAC no coincide con la factura en: total."),
            (leida.Estado, leida.MensajeDelPac));
    }

    [Theory]
    [InlineData("numero_de_certificado, solicitud", "NULL, NULL")]
    [InlineData("numero_de_certificado, solicitud", "'30001000000500003416', '\\x01'")]
    public async Task Un_comprobante_lo_sella_ZURQEN_o_lleva_su_solicitud(string columnas, string valores)
    {
        var id = await Emitida(await Cuenta(), 1);
        await using var db = Contexto();

#pragma warning disable EF1002 // Textos fijos de esta prueba, no datos de fuera.
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync($$"""
            INSERT INTO facturacion.comprobantes (id, empresa_id, creado_en, factura_id, numero, xml, {{columnas}})
            VALUES (gen_random_uuid(), {0}, now(), {1}, 9, '\\x01', {{valores}})
            """, empresa, id));
#pragma warning restore EF1002

        Assert.Equal("ck_comprobantes_quien_sella", error.ConstraintName);
    }

    [Fact]
    public async Task Solo_se_toma_lo_que_esta_en_turno()
    {
        var cuenta = await Cuenta();
        var id = await Emitida(cuenta, 1);
        var despues = await Emitida(cuenta, 2, ahora.AddMinutes(1));

        Assert.Null(await Tomar(ahora.AddSeconds(-1)));
        Assert.Equal(id, await Tomar(ahora.AddMinutes(5)));
        Assert.Null(await Tomar(ahora.AddMinutes(5), Guid.CreateVersion7()));

        // Otro Worker la está mandando; si se cae, se toma al terminar su reserva.
        await Cambiar(id, f => f.IniciarIntento(ahora));
        Assert.Equal(despues, await Tomar(ahora.AddMinutes(1)));
        Assert.Equal(id, await Tomar(ahora.AddMinutes(2)));

        // Bloqueada por otra transacción: se salta.
        await using var db = Contexto();
        await new FacturasRepositorioEf(db).ObtenerParaCambiarAsync(id, default);
        Assert.Equal(despues, await Tomar(ahora.AddMinutes(2)));
    }

    [Fact]
    public async Task Las_de_una_cuenta_detenida_esperan_hasta_que_vencen()
    {
        var id = await Emitida(await Cuenta(PacSimulado.SinTimbres), 1);
        await Correr();

        await using (var db = Contexto())
        {
            Assert.Equal("La cuenta del PAC se quedó sin timbres.", (await db.CuentasDePac.SingleAsync()).MotivoDePausa);
        }

        Assert.Null(await Tomar(ahora.AddHours(71)));
        await Correr(ahora.AddHours(72));
        Assert.Equal((EstadoDeFactura.Vencida, true), ((await Leer(id)).Estado, (await Leer(id)).EsperaAlPac));
        Assert.Null(await Tomar(ahora.AddHours(100)));
    }

    [Fact]
    public async Task Una_corregida_se_manda_con_su_XML_nuevo()
    {
        var cuenta = await Cuenta();
        var id = await Emitida(cuenta, 1);
        await Cambiar(id, f => f.Rechazar("1", "x"));
        await using (var db = Contexto())
        {
            var factura = (await new FacturasRepositorioEf(db).ObtenerParaCambiarAsync(id, default))!;
            factura.Emitir(Crear.Emision(1, "clave-2"), cuenta.Id, ahora);
            db.Comprobantes.Add(Comprobante.Crear(id, 2, "30001000000500003416", Crear.Xml("CORREGIDA")));
            await Guardar(db);
        }

        await Correr();

        await using var lectura = Contexto();
        var timbre = await lectura.Timbres.SingleAsync();
        Assert.Contains("CORREGIDA", System.Text.Encoding.UTF8.GetString(timbre.Xml));
        Assert.Equal(2, (await lectura.Comprobantes.SingleAsync(c => c.Id == timbre.ComprobanteId)).Numero);
    }

    [Fact]
    public async Task Una_cuenta_anterior_olvida_sus_credenciales_hasta_que_no_le_queda_nada()
    {
        var anterior = await Cuenta();
        var id = await Emitida(anterior, 1, ahora.AddHours(1));
        await using (var db = Contexto())
        {
            (await db.CuentasDePac.SingleAsync()).Desactivar();
            db.CuentasDePac.Add(Crear.Cuenta(empresaId: empresa));
            await Guardar(db);
        }

        async Task<int> ConCredenciales()
        {
            await using var db = Contexto();
            return await db.CuentasDePac.CountAsync(c => c.Secreto != null);
        }

        await Correr();
        Assert.Equal(2, await ConCredenciales());
        await Correr(ahora.AddHours(1));
        Assert.Equal(EstadoDeFactura.Timbrada, (await Leer(id)).Estado);
        await Correr(ahora.AddHours(1));
        Assert.Equal(1, await ConCredenciales());
        // La activa las conserva.
        await using var lectura = Contexto();
        Assert.NotNull((await new CuentasDePacRepositorioEf(lectura).ObtenerActivaAsync(default))!.Secreto);
    }

    [Fact]
    public async Task Quien_cambia_el_PAC_espera_a_que_termine_la_factura_que_se_esta_emitiendo()
    {
        var cuenta = await Cuenta();
        await using var emite = Contexto();
        Assert.Equal(cuenta.Id, (await new CuentasDePacRepositorioEf(emite).ObtenerActivaParaEmitirAsync(default))!.Id);

        await using var cambia = Contexto();
        var espera = new CuentasDePacRepositorioEf(cambia).ListarParaCambiarAsync(default);
        await Task.Delay(200);
        Assert.False(espera.IsCompleted);
        await Guardar(emite);

        Assert.Single(await espera);
    }

    [Fact]
    public async Task RF_FAC_11_por_atender_son_las_rechazadas_las_vencidas_y_las_de_una_cuenta_detenida()
    {
        var cuenta = await Cuenta();
        await Emitida(cuenta, 1);
        var rechazada = await Emitida(cuenta, 2);
        var vencida = await Emitida(cuenta, 3);
        var descartada = await Emitida(cuenta, 4);
        await Cambiar(rechazada, f => f.Rechazar("1", "x"));
        await Cambiar(vencida, f => f.Vencer());
        await Cambiar(descartada, f =>
        {
            f.Rechazar("1", "x");
            f.Descartar("x");
        });

        async Task<(IEnumerable<long?> Folios, int Cuantas, IReadOnlyList<string> Pausas, int EnEspera)> Leidas(Guid? de = null)
        {
            await using var db = Contexto(de);
            var avisos = new AvisosDeTimbradoRepositorioEf(db);
            var lista = await new FacturasRepositorioEf(db).ListarAsync(
                [], true, Zurqen.Compartido.Aplicacion.SolicitudDePagina.Crear(null, null).Valor, default);
            return (
                lista.Select(f => f.Folio).Order(),
                await avisos.ContarPorAtenderAsync(default),
                await avisos.ListarPausasAsync(default),
                await avisos.ContarEnEsperaAsync(default));
        }

        var normal = await Leidas();
        Assert.Equal([2L, 3L], normal.Folios);
        Assert.Equal((2, 0, 2), (normal.Cuantas, normal.Pausas.Count, normal.EnEspera));

        await using (var db = Contexto())
        {
            (await new TimbradoRepositorioEf(db).ObtenerCuentaParaCambiarAsync(cuenta.Id, default)).Pausar("Sin timbres.", ahora);
            await Guardar(db);
        }

        var detenida = await Leidas();
        Assert.Equal([1L, 2L, 3L], detenida.Folios);
        Assert.Equal(["Sin timbres."], detenida.Pausas);
        Assert.Equal(3, detenida.Cuantas);
        var ajena = await Leidas(Guid.CreateVersion7());
        Assert.Equal((0, 0, 0), (ajena.Cuantas, ajena.Pausas.Count, ajena.EnEspera));
    }

    [Fact]
    public async Task RF_FAC_05_nada_de_una_factura_timbrada_se_cambia_ni_se_borra()
    {
        var id = await Emitida(await Cuenta(), 1);
        await Correr();
        await using var db = Contexto();
        string[] intentos =
        [
            "UPDATE facturacion.facturas SET observaciones = 'x'",
            "DELETE FROM facturacion.facturas",
            "UPDATE facturacion.partidas_de_factura SET descripcion = 'x'",
            "DELETE FROM facturacion.partidas_de_factura",
            "UPDATE facturacion.impuestos_de_partida SET orden = 5",
            "DELETE FROM facturacion.impuestos_de_partida",
            "UPDATE facturacion.timbres SET xml = ''",
            "DELETE FROM facturacion.timbres",
            $"""
            INSERT INTO facturacion.partidas_de_factura
            SELECT (jsonb_populate_record(p, jsonb_build_object('id', gen_random_uuid()))).* FROM facturacion.partidas_de_factura p
            """,
        ];

        foreach (var sql in intentos)
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql));
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
        }

        Assert.Equal(EstadoDeFactura.Timbrada, (await Leer(id)).Estado);
    }

    [Fact]
    public async Task Los_timbres_no_se_ven_ni_se_crean_desde_otra_empresa()
    {
        await Emitida(await Cuenta(), 1);
        await Correr();
        await using var ajena = Contexto(Guid.CreateVersion7());
        Assert.Equal(0, await ajena.Timbres.CountAsync());

        await using var propia = Contexto();
        var timbre = await propia.Timbres.AsNoTracking().SingleAsync();
        var copia = Timbre.Crear(timbre.FacturaId, timbre.ComprobanteId, new TimbreFiscal(
            Guid.CreateVersion7(), timbre.Fecha, timbre.RfcDelPac, timbre.SelloDelSat, timbre.NumeroDeCertificadoDelSat, timbre.Xml));
        copia.AsignarEmpresa(empresa);
        ajena.Timbres.Add(copia);
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => ajena.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Theory]
    [InlineData("estado = 'Rechazada'", "ck_facturas_en_turno")]
    [InlineData("cuenta_de_pac_id = NULL", "ck_facturas_en_turno")]
    [InlineData("proximo_intento_en = NULL, intento_en_curso_hasta = now()", "ck_facturas_en_turno")]
    [InlineData("motivo_de_descarte = 'x'", "ck_facturas_descarte")]
    [InlineData("estado = 'Descartada', proximo_intento_en = NULL", "ck_facturas_descarte")]
    public async Task La_base_rechaza_un_estado_que_no_cuadra(string cambio, string restriccion)
    {
        await Emitida(await Cuenta(), 1);
        await using var db = Contexto();

#pragma warning disable EF1002 // «cambio» es un texto fijo de esta prueba, no un dato de fuera.
        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync($"UPDATE facturacion.facturas SET {cambio}"));
#pragma warning restore EF1002

        Assert.Equal(restriccion, error.ConstraintName);
    }
}
