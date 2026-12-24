using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Aplicacion.Timbrado;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Aplicacion;

/// <summary>RF-FAC-11 y RF-FAC-04: qué puede hacer quien timbra con una factura que no quedó timbrada.</summary>
public sealed class CorregirFacturaTests
{
    private readonly Escenario e = new();

    /// <summary>Solo busca la cuenta: lo demás es del Worker.</summary>
    private sealed class CuentasParaReintentar(CuentasDePacEnMemoria cuentas) : ITimbradoRepositorio
    {
        public Task<CuentaDePac> ObtenerCuentaParaCambiarAsync(Guid id, CancellationToken ct) => cuentas.ObtenerAsync(id, ct);

        public Task<FacturaEnTurno?> TomarSiguienteAsync(DateTimeOffset ahora, CancellationToken ct) => throw new NotSupportedException();

        public Task<FacturaEnTurno> ObtenerParaResolverAsync(Guid facturaId, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<CuentaDePac>> ListarCuentasTerminadasAsync(CancellationToken ct) => throw new NotSupportedException();

        public void Agregar(Timbre timbre) => throw new NotSupportedException();
    }

    private Factura Factura => e.Facturas.Guardadas[0];

    private RegistroPedido Ultimo => e.Bitacora.Registros[^1];

    private async Task<Guid> Emitida()
    {
        var id = (await e.CrearAsync(e.Captura())).Valor.Id;
        await e.EmitirAsync(id);
        return id;
    }

    private async Task<Guid> Rechazada()
    {
        var id = await Emitida();
        Factura.Rechazar("CFDI40148", "Código postal.");
        return id;
    }

    private Task<Resultado<FacturaDto>> Descartar(Guid id, string? motivo = " El cliente ya no la quiso. ") =>
        new DescartarFacturaManejador(e.Facturas, e.Presentacion, e.Bitacora, e.Unidad)
            .ManejarAsync(new DescartarFactura(id, motivo), default);

    private Task<Resultado<FacturaDto>> Reintentar(Guid id) =>
        new ReintentarTimbradoManejador(
            e.Facturas, new CuentasParaReintentar(e.Cuentas), e.Presentacion, e.Bitacora, e.Unidad,
            new RelojFijo(Escenario.Ahora.AddMinutes(5))).ManejarAsync(new ReintentarTimbrado(id), default);

    private static string Conflicto<T>(Resultado<T> resultado) => Assert.IsType<ErrorDeConflicto>(resultado.Error).Mensaje;

    [Fact]
    public async Task Una_rechazada_se_corrige_y_conserva_su_folio_su_sucursal_y_su_serie()
    {
        var id = await Rechazada();

        var dto = (await e.EditarAsync(id, e.Captura(new PartidaCapturada(e.Laptop.Id, "3", null)))).Valor;

        Assert.Equal(
            (EstadoDeFactura.Rechazada, "F1", "3480.00", true), (dto.Estado, dto.Emision!.Folio, dto.Totales.Total, dto.PuedeCorregirse));
        Assert.Equal("factura.editada", Ultimo.Accion);

        var serie = e.Serie with { Id = Guid.CreateVersion7(), Prefijo = "G" };
        e.Series.Add(serie);
        foreach (var otra in new[] { e.Captura() with { SerieId = serie.Id }, e.Captura() with { SucursalId = Guid.CreateVersion7() } })
        {
            var error = Assert.IsType<ErrorDeValidacion>((await e.EditarAsync(id, otra)).Error);
            Assert.Equal(["La factura ya tiene el folio F1: conserva su sucursal y su serie."], error.Errores["serieId"]);
        }
    }

    [Fact]
    public async Task Una_rechazada_no_se_elimina_porque_tiene_folio()
    {
        var id = await Rechazada();

        Assert.Equal(
            "La factura ya tiene el folio F1 y no se elimina. Si no se va a timbrar, descártala.", Conflicto(await e.EliminarAsync(id)));
        Assert.Single(e.Facturas.Guardadas);
    }

    [Fact]
    public async Task Se_descarta_con_su_motivo_y_ya_no_se_toca()
    {
        var id = await Rechazada();

        var dto = (await Descartar(id)).Valor;

        Assert.Equal(
            (EstadoDeFactura.Descartada, "El cliente ya no la quiso.", "F1", false),
            (dto.Estado, dto.MotivoDeDescarte, dto.Emision!.Folio, dto.PuedeCorregirse));
        Assert.Null(dto.Seguimiento);
        Assert.Empty(dto.Avisos);
        Assert.Equal(("factura.descartada", "factura", (Guid?)id), (Ultimo.Accion, Ultimo.Entidad, Ultimo.EntidadId));
        Assert.Equal(new DescarteEnBitacora(EstadoDeFactura.Rechazada, "F1", null), Ultimo.Antes);
        Assert.Equal(new DescarteEnBitacora(EstadoDeFactura.Descartada, "F1", "El cliente ya no la quiso."), Ultimo.Despues);

        const string yaNo = "La factura F1 se descartó y no se puede cambiar.";
        Assert.Equal(yaNo, Conflicto(await Descartar(id)));
        Assert.Equal(yaNo, Conflicto(await e.EditarAsync(id, e.Captura())));
        Assert.Equal(yaNo, Conflicto(await e.EliminarAsync(id)));
        Assert.Equal(yaNo, Conflicto(await e.EmitirAsync(id, "clave-2")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData(501)]
    public async Task Descartar_exige_un_motivo(object? motivo)
    {
        var id = await Rechazada();

        var error = (await Descartar(id, motivo is int n ? new string('a', n) : (string?)motivo)).Error;

        Assert.Equal(
            ["Escribe por qué se descarta, en hasta 500 caracteres."], Assert.IsType<ErrorDeValidacion>(error).Errores["motivo"]);
        Assert.Equal(EstadoDeFactura.Rechazada, Factura.Estado);
        Assert.True((await Descartar(id, new string('a', 500))).EsExito);
    }

    [Fact]
    public async Task No_se_descarta_lo_que_podria_estar_timbrado_ni_un_borrador()
    {
        var borrador = (await e.CrearAsync(e.Captura())).Valor.Id;
        Assert.Equal("Un borrador no se descarta: elimínalo.", Conflicto(await Descartar(borrador)));

        await e.EmitirAsync(borrador);
        Assert.Equal("La factura ya se emitió con el folio F1 y no se puede cambiar.", Conflicto(await Descartar(borrador)));
        Assert.Equal(
            "La factura no existe.", Assert.IsType<ErrorNoEncontrado>((await Descartar(Guid.CreateVersion7())).Error).Mensaje);
    }

    [Fact]
    public async Task Reintentar_la_pone_en_turno_ya_y_queda_en_la_bitacora()
    {
        var id = await Emitida();
        Factura.IniciarIntento(Escenario.Ahora);
        Factura.AplazarIntento("No contestó.", Escenario.Ahora.AddHours(1));

        var dto = (await Reintentar(id)).Valor;

        Assert.Equal(Escenario.Ahora.AddMinutes(5), dto.Seguimiento!.ProximoIntentoEn);
        Assert.Equal(("factura.reintentada", "factura", (Guid?)id), (Ultimo.Accion, Ultimo.Entidad, Ultimo.EntidadId));
        Assert.Equal(new TimbradoEnBitacora(EstadoDeFactura.PorTimbrar, "F1", null, null, "No contestó."), Ultimo.Despues);
    }

    [Fact]
    public async Task Reintentar_reanuda_la_cuenta_detenida()
    {
        var id = await Emitida();
        var cuenta = e.Cuentas.Guardadas[0];
        cuenta.Pausar("Sin timbres.", Escenario.Ahora);

        var dto = (await Reintentar(id)).Valor;

        Assert.Null(dto.Seguimiento!.Pausa);
        Assert.Equal((null, null), (cuenta.MotivoDePausa, cuenta.PausadaEn));
        Assert.Equal(("pac.reanudado", "cuenta-de-pac", (Guid?)cuenta.Id), (Ultimo.Accion, Ultimo.Entidad, Ultimo.EntidadId));
        Assert.Equal(new PausaEnBitacora("Simulado", AmbienteDelPac.Pruebas, "Sin timbres."), Ultimo.Antes);
        Assert.Equal(new PausaEnBitacora("Simulado", AmbienteDelPac.Pruebas, null), Ultimo.Despues);
    }

    [Fact]
    public async Task No_se_reintenta_lo_que_ya_contesto_el_PAC()
    {
        var id = await Rechazada();

        Assert.Equal("La factura ya no espera respuesta del PAC. Vuelve a cargar la página.", Conflicto(await Reintentar(id)));
        Assert.Equal(
            "La factura no existe.", Assert.IsType<ErrorNoEncontrado>((await Reintentar(Guid.CreateVersion7())).Error).Mensaje);
    }

    [Fact]
    public async Task Un_conflicto_al_guardar_se_informa()
    {
        var id = await Rechazada();
        var conflicto = new ErrorDeConflicto("Alguien más la cambió.");
        e.Unidad = new UnidadDeTrabajoFalsa(conflicto);
        Assert.Same(conflicto, (await Descartar(id)).Error);

        e.Unidad = new UnidadDeTrabajoFalsa();
        e.Facturas.Guardadas.Clear();
        var otra = await Emitida();
        e.Unidad = new UnidadDeTrabajoFalsa(conflicto);
        Assert.Same(conflicto, (await Reintentar(otra)).Error);
    }

    private sealed class Avisos(int porAtender, int enEspera) : IAvisosDeTimbradoRepositorio
    {
        public Task<int> ContarPorAtenderAsync(CancellationToken ct) => Task.FromResult(porAtender);

        public Task<IReadOnlyList<string>> ListarPausasAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>(["Sin timbres."]);

        public Task<int> ContarEnEsperaAsync(CancellationToken ct) => Task.FromResult(enEspera);
    }

    [Fact]
    public async Task Los_avisos_dicen_cuantas_atender_y_por_que_esta_detenido()
    {
        var dto = (await new ObtenerAvisosDeTimbradoManejador(new Avisos(3, 0))
            .ManejarAsync(new ObtenerAvisosDeTimbrado(), default)).Valor;

        Assert.Equal(3, dto.PorAtender);
        Assert.Equal(["Sin timbres."], dto.Pausas);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, "Hay 1 factura que todavía espera respuesta del PAC. Desactiva Facturación cuando termine.")]
    [InlineData(2, "Hay 2 facturas que todavía esperan respuesta del PAC. Desactiva Facturación cuando terminen.")]
    public async Task RF_NUC_13_no_se_desactiva_con_facturas_en_espera(int enEspera, string? motivo)
    {
        var revision = new FacturasPorTimbrarAlDesactivar(new Avisos(0, enEspera));

        Assert.Equal("facturacion", revision.Modulo);
        Assert.Equal(motivo, await revision.MotivoAsync(default));
    }
}
