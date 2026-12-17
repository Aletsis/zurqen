using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Instalacion;
using Zurqen.Nucleo.Dominio.Instalacion;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>RNF-SEG-06: el candado entre la configuración y el modo guardado en la base.</summary>
public sealed class InstalacionManejadoresTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 17, 6, 0, 0, TimeSpan.Zero);

    private static ComprobarInstalacionManejador Comprobar(ModoDeInstalacion configurado, InstalacionEnMemoria base_) =>
        new(new InstalacionConfigurada(configurado), base_, new RelojFalso(Ahora));

    [Theory]
    [InlineData(ModoDeInstalacion.Dedicada)]
    [InlineData(ModoDeInstalacion.Compartida)]
    public async Task La_primera_vez_guarda_el_modo_configurado(ModoDeInstalacion modo)
    {
        var base_ = new InstalacionEnMemoria();

        var resultado = await Comprobar(modo, base_).ManejarAsync(new ComprobarInstalacion(), default);

        Assert.Same(SinContenido.Valor, resultado.Valor);
        Assert.Equal(modo, base_.Guardada!.Modo);
        Assert.Equal(Ahora, base_.Guardada.FijadaEn);
    }

    [Fact]
    public async Task Con_el_mismo_modo_arranca_sin_cambiar_lo_guardado()
    {
        var guardada = InstalacionGuardada.Fijar(ModoDeInstalacion.Dedicada, Ahora.AddYears(-1));
        var base_ = new InstalacionEnMemoria(guardada);

        var resultado = await Comprobar(ModoDeInstalacion.Dedicada, base_)
            .ManejarAsync(new ComprobarInstalacion(), default);

        Assert.True(resultado.EsExito);
        Assert.Same(guardada, base_.Guardada);
        Assert.Equal(Ahora.AddYears(-1), guardada.FijadaEn);
    }

    [Theory]
    [InlineData(ModoDeInstalacion.Dedicada, ModoDeInstalacion.Compartida)]
    [InlineData(ModoDeInstalacion.Compartida, ModoDeInstalacion.Dedicada)]
    public async Task Si_la_configuracion_dice_otro_modo_no_arranca_y_dice_como_corregirlo(
        ModoDeInstalacion guardado, ModoDeInstalacion configurado)
    {
        var base_ = new InstalacionEnMemoria(InstalacionGuardada.Fijar(guardado, Ahora));

        var resultado = await Comprobar(configurado, base_).ManejarAsync(new ComprobarInstalacion(), default);

        var error = Assert.IsType<ErrorDeConflicto>(resultado.Error);
        Assert.Equal(
            $"La base de datos se instaló como {guardado} y Zurqen:Instalacion dice {configurado}. Si el cambio es a "
            + $"propósito, hazlo primero con el Worker (cambiar-modo-de-instalacion --modo {configurado}); si no, "
            + "corrige Zurqen:Instalacion.",
            error.Mensaje);
        Assert.Equal(guardado, base_.Guardada!.Modo);
    }

    private static CambiarModoDeInstalacionManejador Cambiar(
        InstalacionEnMemoria base_, UnidadDeTrabajoFalsa? unidad = null) =>
        new(base_, unidad ?? new UnidadDeTrabajoFalsa(), new RelojFalso(Ahora));

    [Theory]
    [InlineData("Compartida")]
    [InlineData(" compartida ")]
    public async Task Cambiar_el_modo_lo_guarda_con_la_fecha(string modo)
    {
        var base_ = new InstalacionEnMemoria(InstalacionGuardada.Fijar(ModoDeInstalacion.Dedicada, Ahora.AddYears(-1)));
        var unidad = new UnidadDeTrabajoFalsa();

        var resultado = await Cambiar(base_, unidad).ManejarAsync(new CambiarModoDeInstalacion(modo), default);

        Assert.Equal(
            new ModoDeInstalacionCambiado(ModoDeInstalacion.Dedicada, ModoDeInstalacion.Compartida), resultado.Valor);
        Assert.Equal(ModoDeInstalacion.Compartida, base_.Guardada!.Modo);
        Assert.Equal(Ahora, base_.Guardada.ModoCambiadoEn);
        Assert.Equal(1, unidad.Guardados);
    }

    [Fact]
    public async Task Si_ningun_host_ha_arrancado_lo_fija_sin_modo_anterior()
    {
        var base_ = new InstalacionEnMemoria();
        var unidad = new UnidadDeTrabajoFalsa();

        var resultado = await Cambiar(base_, unidad).ManejarAsync(new CambiarModoDeInstalacion("Dedicada"), default);

        Assert.Equal(new ModoDeInstalacionCambiado(null, ModoDeInstalacion.Dedicada), resultado.Valor);
        Assert.Equal(ModoDeInstalacion.Dedicada, base_.Guardada!.Modo);
        Assert.Equal(Ahora, base_.Guardada.FijadaEn);
        Assert.Null(base_.Guardada.ModoCambiadoEn);
        Assert.Equal(1, unidad.Guardados);
    }

    [Fact]
    public async Task Pedir_el_mismo_modo_no_guarda_y_lo_dice()
    {
        var base_ = new InstalacionEnMemoria(InstalacionGuardada.Fijar(ModoDeInstalacion.Dedicada, Ahora));
        var unidad = new UnidadDeTrabajoFalsa();

        var resultado = await Cambiar(base_, unidad).ManejarAsync(new CambiarModoDeInstalacion("dedicada"), default);

        var error = Assert.IsType<ErrorDeRegla>(resultado.Error);
        Assert.Equal("La instalación ya es Dedicada; no se cambió nada.", error.Mensaje);
        Assert.Equal(0, unidad.Guardados);
    }

    [Theory]
    [InlineData(null, "Indica el modo: Dedicada o Compartida.")]
    [InlineData(" ", "Indica el modo: Dedicada o Compartida.")]
    [InlineData("SaaS", "El modo debe ser Dedicada o Compartida.")]
    [InlineData("1", "El modo debe ser Dedicada o Compartida.")]
    public async Task Un_modo_que_falta_o_no_existe_es_un_error_del_argumento(string? modo, string mensaje)
    {
        var base_ = new InstalacionEnMemoria(InstalacionGuardada.Fijar(ModoDeInstalacion.Dedicada, Ahora));
        var unidad = new UnidadDeTrabajoFalsa();

        var resultado = await Cambiar(base_, unidad).ManejarAsync(new CambiarModoDeInstalacion(modo), default);

        var error = Assert.IsType<ErrorDeValidacion>(resultado.Error);
        Assert.Equal([mensaje], error.Errores["modo"]);
        Assert.Equal(ModoDeInstalacion.Dedicada, base_.Guardada!.Modo);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task Si_no_se_puede_guardar_regresa_el_error()
    {
        var base_ = new InstalacionEnMemoria();
        var conflicto = new ErrorDeConflicto("El registro ya existe.");

        var resultado = await Cambiar(base_, new UnidadDeTrabajoFalsa(conflicto))
            .ManejarAsync(new CambiarModoDeInstalacion("Compartida"), default);

        Assert.Same(conflicto, resultado.Error);
    }

    [Theory]
    [InlineData(ModoDeInstalacion.Dedicada, true)]
    [InlineData(ModoDeInstalacion.Compartida, false)]
    public async Task Solo_una_instalacion_dedicada_acepta_nombre_de_usuario(ModoDeInstalacion modo, bool acepta)
    {
        var manejador = new ObtenerInstalacionManejador(new InstalacionConfigurada(modo));

        var resultado = await manejador.ManejarAsync(new ObtenerInstalacion(), default);

        Assert.Equal(new InstalacionDto(acepta), resultado.Valor);
    }
}
