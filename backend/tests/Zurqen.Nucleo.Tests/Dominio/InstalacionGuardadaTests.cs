using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Instalacion;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>RNF-SEG-06: el modo con que se instaló ZURQEN.</summary>
public sealed class InstalacionGuardadaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 17, 6, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Se_fija_en_la_unica_fila_sin_cambios_de_modo()
    {
        var instalacion = InstalacionGuardada.Fijar(ModoDeInstalacion.Compartida, Ahora);

        Assert.Equal(1, instalacion.Id);
        Assert.Equal(ModoDeInstalacion.Compartida, instalacion.Modo);
        Assert.Equal(Ahora, instalacion.FijadaEn);
        Assert.Null(instalacion.ModoCambiadoEn);
    }

    [Fact]
    public void Cambiar_el_modo_registra_cuando_sin_tocar_cuando_se_fijo()
    {
        var instalacion = InstalacionGuardada.Fijar(ModoDeInstalacion.Dedicada, Ahora);

        var resultado = instalacion.CambiarModo(ModoDeInstalacion.Compartida, Ahora.AddDays(3));

        Assert.True(resultado.EsExito);
        Assert.Equal(ModoDeInstalacion.Compartida, instalacion.Modo);
        Assert.Equal(Ahora.AddDays(3), instalacion.ModoCambiadoEn);
        Assert.Equal(Ahora, instalacion.FijadaEn);
    }

    [Theory]
    [InlineData(ModoDeInstalacion.Dedicada)]
    [InlineData(ModoDeInstalacion.Compartida)]
    public void Pedir_el_mismo_modo_es_un_error_que_lo_dice(ModoDeInstalacion modo)
    {
        var instalacion = InstalacionGuardada.Fijar(modo, Ahora);

        var error = Assert.IsType<ErrorDeRegla>(instalacion.CambiarModo(modo, Ahora.AddDays(1)).Error);

        Assert.Equal($"La instalación ya es {modo}; no se cambió nada.", error.Mensaje);
        Assert.Null(instalacion.ModoCambiadoEn);
    }
}
