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
}
