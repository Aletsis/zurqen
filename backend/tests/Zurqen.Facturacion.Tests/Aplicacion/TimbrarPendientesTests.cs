using Microsoft.Extensions.Logging.Abstractions;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Facturacion.Aplicacion.Archivos;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Aplicacion.Timbrado;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Infraestructura.Pac;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Aplicacion;

/// <summary>RF-FAC-03 y RF-FAC-04: qué hace el Worker con cada respuesta del PAC.</summary>
public sealed class TimbrarPendientesTests
{
    private sealed class EnMemoria : ITimbradoRepositorio
    {
        public List<FacturaEnTurno> Facturas { get; } = [];

        public List<CuentaDePac> Terminadas { get; } = [];

        public List<Timbre> Timbres { get; } = [];

        public Task<FacturaEnTurno?> TomarSiguienteAsync(DateTimeOffset ahora, CancellationToken ct) =>
            Task.FromResult(Facturas.FirstOrDefault(t =>
                t.Factura.ProximoIntentoEn <= ahora
                && !(t.Factura.IntentoEnCursoHasta > ahora)
                && (t.Cuenta.PausadaEn is null || (t.Factura.Estado == EstadoDeFactura.PorTimbrar && t.Factura.VenceEn <= ahora))));

        public Task<FacturaEnTurno> ObtenerParaResolverAsync(Guid facturaId, CancellationToken ct) =>
            Task.FromResult(Facturas.Single(t => t.Factura.Id == facturaId));

        public Task<CuentaDePac> ObtenerCuentaParaCambiarAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<CuentaDePac>> ListarCuentasTerminadasAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CuentaDePac>>([.. Terminadas]);

        public void Agregar(Timbre timbre) => Timbres.Add(timbre);
    }

    private readonly EnMemoria repositorio = new();
    private readonly PacFalso pac = new();
    private readonly PacSimulado simulado = new(TimeProvider.System);
    private readonly BitacoraEnMemoria bitacora = new();
    private readonly FacturasEnMemoria facturas = new();
    private readonly ArchivosEnMemoria archivos = new();
    private readonly CuentaDePac cuenta = Crear.Cuenta("secreto", "Falso");
    private readonly EmpresaActual empresa = new();
    private DateTimeOffset ahora = Crear.Ahora;
    private UnidadDeTrabajoFalsa unidad = new();

    public TimbrarPendientesTests() => empresa.Establecer(Crear.Empresa);

    private Factura EnTurno(string sello = "AA==", CuentaDePac? de = null)
    {
        var factura = Crear.Emitida();
        repositorio.Facturas.Add(new FacturaEnTurno(
            factura, de ?? cuenta, Comprobante.Crear(factura.Id, 1, "30001000000500003416", Crear.Xml(sello))));
        return factura;
    }

    /// <summary>El temporizador suena cuando la prueba lo dice.</summary>
    private sealed class RelojConAlarma : TimeProvider
    {
        public TimeSpan? Plazo { get; private set; }

        public Action Sonar { get; private set; } = () => { };

        public override DateTimeOffset GetUtcNow() => Crear.Ahora;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            (Plazo, Sonar) = (dueTime, () => callback(state));
            return System.CreateTimer(_ => { }, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }

    private Task Correr(TimeProvider? reloj = null) =>
        new TimbrarPendientes(
            repositorio,
            Proveedores.De("Development", false, simulado, pac),
            new CredencialesDelPac(new CifradorFalso(), empresa),
            new ArchivosDeFactura(facturas, archivos, new CatalogosFalsos(), new PdfFalso()),
            bitacora,
            unidad,
            reloj ?? new RelojFijo(ahora),
            NullLogger<TimbrarPendientes>.Instance).EjecutarAsync(default);

    [Fact]
    public async Task RF_FAC_06_al_timbrar_se_guardan_sus_archivos_y_si_no_se_puede_sigue_timbrada()
    {
        var (una, otra) = (EnTurno("AA=="), EnTurno("BB=="));
        foreach (var factura in new[] { una, otra })
        {
            facturas.Timbradas[factura.Id] = new FacturaTimbrada(
                "F12", Crear.Ahora.DateTime, factura.Id, Crear.Timbrado(factura), null, AmbienteDelPac.Pruebas, null);
        }

        archivos.Falla = true;
        pac.AlTimbrar = xml =>
        {
            // La primera no se pudo guardar; con la segunda ya hay espacio.
            archivos.Falla = una.Estado != EstadoDeFactura.Timbrada;
            return TimbreDe(xml);
        };

        await Correr();

        Assert.All([una, otra], f => Assert.Equal((EstadoDeFactura.Timbrada, 1), (f.Estado, f.Intentos)));
        Assert.Equal(2, repositorio.Timbres.Count);
        Assert.Equal(
            [$"facturas/2027/01/{otra.Id}.pdf", $"facturas/2027/01/{otra.Id}.xml"], archivos.Guardados.Keys.Order());
    }

    [Fact]
    public async Task RF_FAC_06_sin_timbre_no_se_guarda_ningun_archivo()
    {
        var factura = EnTurno();
        facturas.Timbradas[factura.Id] = new FacturaTimbrada(
            "F12", Crear.Ahora.DateTime, factura.Id, Crear.Timbrado(factura), null, AmbienteDelPac.Pruebas, null);
        Contesta(new RespuestaDelPac.Rechazado("1", "x"));

        await Correr();

        Assert.Empty(archivos.Guardados);
    }

    private void Contesta(RespuestaDelPac respuesta) =>
        (pac.AlTimbrar, pac.AlBuscar) = (_ => Task.FromResult(respuesta), _ => Task.FromResult(respuesta));

    private Task<RespuestaDelPac> TimbreDe(byte[] xml) =>
        simulado.TimbrarAsync(new CfdiParaElPac(xml, null), new AccesoAlPac(AmbienteDelPac.Pruebas, FormaDeAcceso.Token, null, "x"), default);

    private IEnumerable<string> Acciones => bitacora.Registros.Select(r => r.Accion);

    [Fact]
    public async Task Al_minuto_se_deja_de_esperar_al_PAC_y_no_se_sabe_si_timbro()
    {
        var factura = EnTurno();
        var reloj = new RelojConAlarma();
        pac.AlTimbrar = async _ =>
        {
            reloj.Sonar();
            await Task.Delay(Timeout.Infinite, pac.Cancelacion).WaitAsync(TimeSpan.FromSeconds(5));
            throw new InvalidOperationException("Nunca llega aquí.");
        };

        await Correr(reloj);

        Assert.Equal(TimeSpan.FromMinutes(1), reloj.Plazo);
        Assert.True(pac.Cancelacion.IsCancellationRequested);
        Assert.Equal((EstadoDeFactura.PorTimbrar, "PAC Falso no contestó."), (factura.Estado, factura.MensajeDelPac));
    }

    [Fact]
    public async Task Timbra_todo_lo_pendiente_con_el_XML_guardado_y_guarda_el_timbre()
    {
        var (una, otra) = (EnTurno("AA=="), EnTurno("BB=="));
        var mandados = new List<byte[]>();
        pac.AlTimbrar = xml =>
        {
            mandados.Add(xml);
            Assert.NotNull(repositorio.Facturas[mandados.Count - 1].Factura.IntentoEnCursoHasta);
            // El intento ya se guardó antes de llamar.
            Assert.Equal((mandados.Count * 2) - 1, unidad.Guardados);
            return TimbreDe(xml);
        };

        await Correr();

        Assert.All([una, otra], f => Assert.Equal((EstadoDeFactura.Timbrada, 1), (f.Estado, f.Intentos)));
        Assert.Equal(repositorio.Facturas.Select(t => t.Comprobante.Xml), mandados);
        Assert.Equal(
            repositorio.Facturas.Select(t => (t.Factura.Id, t.Comprobante.Id)),
            repositorio.Timbres.Select(t => (t.FacturaId, t.ComprobanteId)));
        var timbre = repositorio.Timbres[0];
        Assert.Contains(timbre.Uuid.ToString().ToUpperInvariant(), System.Text.Encoding.UTF8.GetString(timbre.Xml));
        Assert.Equal(
            ("AAA010101AAA", "U0lNVUxBRE8=", "00000000000000000000"),
            (timbre.RfcDelPac, timbre.SelloDelSat, timbre.NumeroDeCertificadoDelSat));
        Assert.Equal("secreto", pac.Accesos[0].Secreto);

        Assert.Equal(["factura.timbrada", "factura.timbrada"], Acciones);
        var registro = bitacora.Registros[0];
        Assert.Equal(("factura", (Guid?)una.Id), (registro.Entidad, registro.EntidadId));
        Assert.Equal(new TimbradoEnBitacora(EstadoDeFactura.PorTimbrar, "F12", null, null, null), registro.Antes);
        Assert.Equal(new TimbradoEnBitacora(EstadoDeFactura.Timbrada, "F12", timbre.Uuid, null, null), registro.Despues);
    }

    [Fact]
    public async Task Un_rechazo_se_guarda_con_su_motivo_y_sigue_con_las_demas()
    {
        var (mala, buena) = (EnTurno("AA=="), EnTurno("BB=="));
        pac.AlTimbrar = xml => xml == repositorio.Facturas[0].Comprobante.Xml
            ? Task.FromResult<RespuestaDelPac>(new RespuestaDelPac.Rechazado("CFDI40148", "Código postal."))
            : TimbreDe(xml);

        await Correr();

        Assert.Equal(
            (EstadoDeFactura.Rechazada, "CFDI40148", "Código postal."), (mala.Estado, mala.CodigoDelPac, mala.MensajeDelPac));
        Assert.Equal(EstadoDeFactura.Timbrada, buena.Estado);
        Assert.Equal(["factura.rechazada", "factura.timbrada"], Acciones);
        Assert.Equal(
            new TimbradoEnBitacora(EstadoDeFactura.Rechazada, "F12", null, "CFDI40148", "Código postal."),
            bitacora.Registros[0].Despues);
    }

    [Fact]
    public async Task Sin_respuesta_se_aplaza_y_no_se_insiste_con_las_demas()
    {
        var (una, otra) = (EnTurno(), EnTurno());
        Contesta(new RespuestaDelPac.SinRespuesta("No hay red."));

        await Correr();

        Assert.Equal((ahora.AddSeconds(30), "No hay red."), (una.ProximoIntentoEn, una.MensajeDelPac));
        Assert.Equal((0, ahora), (otra.Intentos, otra.ProximoIntentoEn));
        Assert.Empty(bitacora.Registros);
    }

    [Fact]
    public async Task Si_la_llamada_falla_no_se_sabe_si_timbro_y_se_reintenta()
    {
        var factura = EnTurno();
        pac.AlTimbrar = _ => throw new HttpRequestException("Se cortó.");

        await Correr();

        Assert.Equal(
            (EstadoDeFactura.PorTimbrar, "PAC Falso no contestó.", 1), (factura.Estado, factura.MensajeDelPac, factura.Intentos));
    }

    [Fact]
    public async Task Un_timbre_de_otro_CFDI_no_se_acepta()
    {
        var factura = EnTurno("AA==");
        pac.AlTimbrar = _ => TimbreDe(Crear.Xml("ZZ=="));

        await Correr();

        Assert.Equal(
            (EstadoDeFactura.PorTimbrar, "El PAC regresó un CFDI distinto del que se le mandó.", ahora.AddSeconds(30)),
            (factura.Estado, factura.MensajeDelPac, factura.ProximoIntentoEn));
        Assert.Empty(repositorio.Timbres);
    }

    [Fact]
    public async Task Sin_timbres_o_con_credenciales_malas_se_detiene_la_cuenta_y_las_facturas_esperan()
    {
        var (una, otra) = (EnTurno(), EnTurno());
        Contesta(new RespuestaDelPac.CuentaConProblema("Sin timbres."));

        await Correr();

        Assert.Equal(("Sin timbres.", ahora), (cuenta.MotivoDePausa, cuenta.PausadaEn));
        Assert.All([una, otra], f => Assert.Equal((EstadoDeFactura.PorTimbrar, 0, ahora), (f.Estado, f.Intentos, f.ProximoIntentoEn)));
        Assert.Single(pac.Accesos);
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal(("pac.detenido", "cuenta-de-pac", (Guid?)cuenta.Id), (registro.Accion, registro.Entidad, registro.EntidadId));
        Assert.Equal(new PausaEnBitacora("Falso", AmbienteDelPac.Pruebas, "Sin timbres."), registro.Despues);
    }

    [Fact]
    public async Task Si_mientras_tanto_se_guardaron_otras_credenciales_se_prueba_con_ellas()
    {
        var factura = EnTurno();
        pac.AlTimbrar = xml =>
        {
            if (pac.Accesos.Count > 1)
            {
                return TimbreDe(xml);
            }

            cuenta.CambiarAcceso(
                FormaDeAcceso.Token,
                null,
                new CifradorFalso().Cifrar("nuevo"u8, CuentaDePac.ContextoDelSecreto(Crear.Empresa, cuenta.Id)));
            return Task.FromResult<RespuestaDelPac>(new RespuestaDelPac.CuentaConProblema("Credenciales malas."));
        };

        await Correr();

        Assert.Equal(["secreto", "nuevo"], pac.Accesos.Select(a => a.Secreto));
        Assert.Equal((EstadoDeFactura.Timbrada, null), (factura.Estado, cuenta.MotivoDePausa));
        Assert.Equal(["factura.timbrada"], Acciones);
    }

    [Fact]
    public async Task Sin_PAC_disponible_o_sin_poder_leer_sus_credenciales_se_detiene_la_cuenta()
    {
        var retirado = Crear.Cuenta(proveedor: "Retirado");
        var ilegible = Crear.Cuenta(proveedor: "Falso", empresaId: Guid.CreateVersion7());
        EnTurno(de: retirado);
        EnTurno(de: ilegible);

        await Correr();

        Assert.Equal("Este servidor ya no ofrece el PAC Retirado en el ambiente de la cuenta.", retirado.MotivoDePausa);
        Assert.Equal("No se pudieron leer las credenciales guardadas del PAC. Captúralas otra vez.", ilegible.MotivoDePausa);
        Assert.Empty(pac.Accesos);
    }

    [Fact]
    public async Task A_las_72_horas_vence_y_solo_se_busca_su_timbre()
    {
        var factura = EnTurno();
        ahora = Crear.Ahora.AddHours(72);
        pac.AlBuscar = _ => Task.FromResult<RespuestaDelPac>(new RespuestaDelPac.NoEncontrado());

        await Correr();

        Assert.Equal((EstadoDeFactura.Vencida, true), (factura.Estado, factura.SePuedeCorregir));
        Assert.Equal(["factura.vencida", "factura.sin-timbre"], Acciones);
        Assert.Equal(EstadoDeFactura.PorTimbrar, Assert.IsType<TimbradoEnBitacora>(bitacora.Registros[0].Antes).Estado);
    }

    [Fact]
    public async Task Una_vencida_que_si_se_habia_timbrado_queda_timbrada()
    {
        var factura = EnTurno();
        ahora = Crear.Ahora.AddHours(80);
        pac.AlBuscar = TimbreDe;

        await Correr();

        Assert.Equal(EstadoDeFactura.Timbrada, factura.Estado);
        Assert.Single(repositorio.Timbres);
    }

    [Fact]
    public async Task Un_segundo_antes_de_vencer_todavia_se_manda()
    {
        var factura = EnTurno();
        ahora = Crear.Ahora.AddHours(72).AddSeconds(-1);
        pac.AlTimbrar = TimbreDe;

        await Correr();

        Assert.Equal(EstadoDeFactura.Timbrada, factura.Estado);
    }

    [Fact]
    public async Task Con_la_cuenta_detenida_tambien_vence_pero_no_se_llama_al_PAC()
    {
        var factura = EnTurno();
        cuenta.Pausar("Sin timbres.", ahora);
        await Correr();
        Assert.Equal(EstadoDeFactura.PorTimbrar, factura.Estado);

        ahora = Crear.Ahora.AddHours(72);
        await Correr();

        Assert.Equal((EstadoDeFactura.Vencida, true), (factura.Estado, factura.EsperaAlPac));
        Assert.Null(factura.IntentoEnCursoHasta);
        Assert.Equal(1, unidad.Guardados);
        Assert.Empty(pac.Accesos);
    }

    [Fact]
    public async Task Una_respuesta_que_no_corresponde_al_estado_se_reintenta()
    {
        var porTimbrar = EnTurno();
        Contesta(new RespuestaDelPac.NoEncontrado());
        await Correr();
        Assert.Equal(
            (EstadoDeFactura.PorTimbrar, "El PAC contestó algo que no se esperaba."), (porTimbrar.Estado, porTimbrar.MensajeDelPac));

        ahora = Crear.Ahora.AddHours(72);
        Contesta(new RespuestaDelPac.Rechazado("1", "x"));
        await Correr();
        Assert.Equal((EstadoDeFactura.Vencida, true), (porTimbrar.Estado, porTimbrar.EsperaAlPac));
    }

    [Fact]
    public async Task Una_respuesta_tardia_solo_se_usa_si_trae_el_timbre()
    {
        var factura = EnTurno();
        pac.AlTimbrar = _ =>
        {
            // Otro Worker la tomó al terminar la reserva.
            factura.IniciarIntento(ahora.AddMinutes(3));
            return Task.FromResult<RespuestaDelPac>(new RespuestaDelPac.Rechazado("1", "x"));
        };
        await Correr();
        Assert.Equal((EstadoDeFactura.PorTimbrar, 1), (factura.Estado, unidad.Guardados));

        ahora = ahora.AddMinutes(10);
        pac.AlTimbrar = xml =>
        {
            factura.IniciarIntento(ahora.AddMinutes(3));
            return TimbreDe(xml);
        };
        await Correr();
        Assert.Equal(EstadoDeFactura.Timbrada, factura.Estado);
    }

    [Fact]
    public async Task Si_otro_Worker_ya_la_resolvio_no_se_guarda_otro_timbre()
    {
        var factura = EnTurno();
        pac.AlTimbrar = xml =>
        {
            factura.Timbrar();
            return TimbreDe(xml);
        };

        await Correr();

        Assert.Empty(repositorio.Timbres);
    }

    [Fact]
    public async Task Si_no_se_puede_guardar_falla_para_que_quede_en_los_registros()
    {
        EnTurno();
        unidad = new UnidadDeTrabajoFalsa(new ErrorDeConflicto("El registro ya existe."));

        var falla = await Assert.ThrowsAsync<InvalidOperationException>(() => Correr());

        Assert.Equal("No se pudo guardar el timbrado: El registro ya existe.", falla.Message);
        Assert.Empty(pac.Accesos);
    }

    [Fact]
    public async Task Las_credenciales_que_ya_no_hacen_falta_se_borran()
    {
        await Correr();
        Assert.Equal(0, unidad.Guardados);
        cuenta.Desactivar();
        repositorio.Terminadas.Add(cuenta);

        await Correr();

        Assert.Null(cuenta.Secreto);
        Assert.Equal(1, unidad.Guardados);
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal(("pac.credenciales-borradas", (Guid?)cuenta.Id), (registro.Accion, registro.EntidadId));
        Assert.Equal(
            new CuentaDePacEnBitacora("Falso", AmbienteDelPac.Pruebas, FormaDeAcceso.Token, null, false), registro.Antes);
    }
}
