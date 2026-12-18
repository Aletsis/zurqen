using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Series;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Dominio.Series;
using Zurqen.Nucleo.Dominio.Sucursales;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>RF-NUC-09 y RF-NUC-05: cambios a las series de cada sucursal.</summary>
public sealed class SeriesManejadoresTests
{
    private readonly SeriesEnMemoria series = new();
    private readonly SucursalesEnMemoria sucursales = new();
    private readonly BitacoraEnMemoria bitacora = new();
    private readonly UnidadDeTrabajoFalsa unidad = new();
    private readonly Sucursal norte = Crear.Sucursal();

    public SeriesManejadoresTests() => sucursales.Agregar(norte);

    private Serie Guardar(
        string prefijo, TipoDocumento tipo = TipoDocumento.Factura, bool predeterminada = false, Sucursal? de = null)
    {
        var serie = Crear.Serie(prefijo, tipo, de ?? norte, predeterminada);
        series.Agregar(serie);
        return serie;
    }

    private Task<Resultado<SerieDto>> Agregar(
        string? prefijo, TipoDocumento tipo = TipoDocumento.Factura, Guid? sucursalId = null, IUnidadDeTrabajo? con = null) =>
        new CrearSerieManejador(series, sucursales, bitacora, con ?? unidad)
            .ManejarAsync(new CrearSerie(sucursalId ?? norte.Id, tipo, prefijo), default);

    private Task<Resultado<SerieDto>> Editar(Guid id, string? prefijo, IUnidadDeTrabajo? con = null) =>
        new EditarSerieManejador(series, sucursales, bitacora, con ?? unidad)
            .ManejarAsync(new EditarSerie(id, new CambiosDeSerie(prefijo)), default);

    private Task<Resultado<SerieDto>> CambiarEstado(Guid id, bool activa, IUnidadDeTrabajo? con = null) =>
        new CambiarEstadoDeSerieManejador(series, sucursales, bitacora, con ?? unidad)
            .ManejarAsync(new CambiarEstadoDeSerie(id, activa), default);

    private Task<Resultado<SerieDto>> Elegir(Guid id, IUnidadDeTrabajo? con = null) =>
        new ElegirSeriePredeterminadaManejador(series, sucursales, bitacora, con ?? unidad)
            .ManejarAsync(new ElegirSeriePredeterminada(id), default);

    private static string EnBitacora(string prefijo, bool activa = true, bool predeterminada = false) =>
        $$"""{"sucursal":"NORTE","tipoDocumento":"Factura","prefijo":"{{prefijo}}","activa":{{(activa ? "true" : "false")}},"predeterminada":{{(predeterminada ? "true" : "false")}}}""";

    private void NadaCambio()
    {
        Assert.Empty(bitacora.Registros);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task La_primera_de_su_tipo_en_la_sucursal_queda_como_predeterminada()
    {
        var resultado = await Agregar(" a ");

        var serie = Assert.Single(series.Guardadas);
        Assert.Equal(new SerieDto(serie.Id, norte.Id, TipoDocumento.Factura, "A", 1, true, true), resultado.Valor);
        Assert.Equal(1, unidad.Guardados);
        Assert.True(series.LeidaConBloqueo);
        Assert.Equal(
            [new RegistroPedido("serie.creada", "serie", serie.Id, null, EnBitacora("A", predeterminada: true), null)],
            bitacora.Registros);
    }

    [Fact]
    public async Task Las_siguientes_no_y_cada_sucursal_y_tipo_tienen_la_suya()
    {
        var sur = Crear.Sucursal("SUR");
        sucursales.Agregar(sur);
        await Agregar("A");

        Assert.False((await Agregar("B")).Valor.Predeterminada);
        Assert.True((await Agregar("P", TipoDocumento.Pago)).Valor.Predeterminada);
        Assert.True((await Agregar("S", sucursalId: sur.Id)).Valor.Predeterminada);
    }

    [Fact]
    public async Task El_alta_dice_todo_lo_que_hay_que_corregir_y_no_guarda()
    {
        var error = Assert.IsType<ErrorDeValidacion>((await Agregar("  ", sucursalId: Guid.NewGuid())).Error);

        Assert.Equal(["Elige una sucursal de la empresa."], error.Errores["sucursalId"]);
        Assert.Contains("prefijo", error.Errores.Keys);
        Assert.Equal(
            ["tipoDocumento"], Assert.IsType<ErrorDeValidacion>((await Agregar("A", (TipoDocumento)99)).Error).Errores.Keys);
        Assert.Empty(series.Guardadas);
        NadaCambio();
    }

    [Fact]
    public async Task El_prefijo_no_se_repite_en_la_empresa_para_el_mismo_tipo()
    {
        var sur = Crear.Sucursal("SUR");
        Guardar("NC", TipoDocumento.NotaCredito, de: sur);

        Assert.Equal(
            new ErrorDeConflicto("Ya hay otra serie NC para notas de crédito en la empresa."),
            (await Agregar("nc", TipoDocumento.NotaCredito)).Error);
        NadaCambio();
        Assert.True((await Agregar("nc", TipoDocumento.Factura)).EsExito);
    }

    [Fact]
    public async Task Edita_el_prefijo_y_lo_registra()
    {
        var serie = Guardar("A");

        var resultado = await Editar(serie.Id, "b");

        Assert.Equal(SerieDto.Desde(serie), resultado.Valor);
        Assert.Equal("B", serie.Prefijo.Valor);
        Assert.True(series.LeidaConBloqueo);
        Assert.Equal(1, unidad.Guardados);
        Assert.Equal(
            [new RegistroPedido("serie.editada", "serie", serie.Id, EnBitacora("A"), EnBitacora("B"), null)],
            bitacora.Registros);
    }

    [Fact]
    public async Task Editar_sin_cambios_ni_guarda_ni_registra()
    {
        var serie = Guardar("A");

        Assert.Equal(SerieDto.Desde(serie), (await Editar(serie.Id, "a")).Valor);

        NadaCambio();
    }

    [Fact]
    public async Task Editar_rechaza_un_prefijo_invalido_o_repetido_y_una_serie_que_no_existe()
    {
        var serie = Guardar("A");
        Guardar("B");

        Assert.IsType<ErrorDeValidacion>((await Editar(serie.Id, "")).Error);
        Assert.Equal(
            new ErrorDeConflicto("Ya hay otra serie B para facturas en la empresa."), (await Editar(serie.Id, "B")).Error);
        Assert.Equal(new ErrorNoEncontrado("La serie no existe."), (await Editar(Guid.NewGuid(), "C")).Error);
        NadaCambio();
    }

    [Fact]
    public async Task Editar_una_serie_con_folios_se_niega()
    {
        var serie = Guardar("A");
        typeof(Serie).GetProperty(nameof(Serie.SiguienteFolio))!.SetValue(serie, 2L);

        Assert.IsType<ErrorDeRegla>((await Editar(serie.Id, "B")).Error);
        NadaCambio();
    }

    [Fact]
    public async Task Desactiva_y_vuelve_a_activar()
    {
        var serie = Guardar("A", predeterminada: true);

        Assert.Equal((false, false), Estado(await CambiarEstado(serie.Id, false)));
        Assert.True(series.LeidaConBloqueo);
        Assert.Equal((true, true), Estado(await CambiarEstado(serie.Id, true)));

        Assert.Equal(2, unidad.Guardados);
        Assert.Equal(
            [
                new RegistroPedido("serie.desactivada", "serie", serie.Id,
                    EnBitacora("A", predeterminada: true), EnBitacora("A", activa: false), null),
                new RegistroPedido("serie.activada", "serie", serie.Id,
                    EnBitacora("A", activa: false), EnBitacora("A", predeterminada: true), null),
            ],
            bitacora.Registros);

        static (bool, bool) Estado(Resultado<SerieDto> r) => (r.Valor.Activa, r.Valor.Predeterminada);
    }

    [Fact]
    public async Task Al_activarla_no_le_quita_el_lugar_a_la_predeterminada()
    {
        var serie = Guardar("A");
        serie.Desactivar(true);
        Guardar("B", predeterminada: true);

        Assert.False((await CambiarEstado(serie.Id, true)).Valor.Predeterminada);
    }

    [Fact]
    public async Task La_predeterminada_no_se_desactiva_si_hay_otra()
    {
        var serie = Guardar("A", predeterminada: true);
        Guardar("B");

        Assert.IsType<ErrorDeRegla>((await CambiarEstado(serie.Id, false)).Error);
        NadaCambio();
    }

    [Fact]
    public async Task Pedir_el_estado_que_ya_tiene_no_cambia_nada()
    {
        var serie = Guardar("A");

        Assert.Equal(SerieDto.Desde(serie), (await CambiarEstado(serie.Id, true)).Valor);
        Assert.Equal(new ErrorNoEncontrado("La serie no existe."), (await CambiarEstado(Guid.NewGuid(), true)).Error);
        NadaCambio();
    }

    [Fact]
    public async Task Elegir_otra_predeterminada_le_quita_la_marca_a_la_anterior_y_registra_las_dos()
    {
        var anterior = Guardar("A", predeterminada: true);
        var nueva = Guardar("B");

        var resultado = await Elegir(nueva.Id);

        Assert.True(resultado.Valor.Predeterminada);
        Assert.Equal([anterior.Id], series.SinMarca);
        Assert.True(series.LeidaConBloqueo);
        Assert.Equal(1, unidad.Guardados);
        Assert.Equal(
            [new RegistroPedido("serie.predeterminada-elegida", "serie", nueva.Id,
                EnBitacora("A", predeterminada: true), EnBitacora("B", predeterminada: true), null)],
            bitacora.Registros);
    }

    [Fact]
    public async Task Elegir_la_que_ya_lo_es_una_desactivada_o_una_que_no_existe_no_cambia_nada()
    {
        var predeterminada = Guardar("A", predeterminada: true);
        var desactivada = Guardar("B");
        desactivada.Desactivar(true);

        Assert.Equal(SerieDto.Desde(predeterminada), (await Elegir(predeterminada.Id)).Valor);
        Assert.IsType<ErrorDeRegla>((await Elegir(desactivada.Id)).Error);
        Assert.Equal(new ErrorNoEncontrado("La serie no existe."), (await Elegir(Guid.NewGuid())).Error);
        Assert.Empty(series.SinMarca);
        NadaCambio();
    }

    [Fact]
    public async Task Si_no_se_pudo_guardar_regresa_el_motivo()
    {
        var falla = new ErrorDeConflicto("El registro ya existe.");
        var rota = new UnidadDeTrabajoFalsa(falla);
        var serie = Guardar("A");
        Guardar("B", predeterminada: true);

        Assert.Same(falla, (await Agregar("C", con: rota)).Error);
        Assert.Same(falla, (await Editar(serie.Id, "D", rota)).Error);
        Assert.Same(falla, (await Elegir(serie.Id, rota)).Error);
        Assert.Same(falla, (await CambiarEstado(Guardar("E").Id, false, rota)).Error);
    }
}
