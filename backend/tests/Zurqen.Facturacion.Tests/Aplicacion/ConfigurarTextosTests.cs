using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Aplicacion.Textos;
using Zurqen.Facturacion.Dominio.Textos;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Aplicacion;

/// <summary>RF-FAC-13: qué textos llevan los PDF de la empresa y qué dicen.</summary>
public sealed class ConfigurarTextosTests
{
    private static readonly TextoDelPdfDto Oculto = new(false, null);
    private static readonly TextosDelPdfDto SinConfigurar = new(true, Oculto, Oculto, Oculto);

    private readonly TextosEnMemoria textos = new();
    private readonly BitacoraEnMemoria bitacora = new();
    private UnidadDeTrabajoFalsa unidad = new();

    private Task<Resultado<TextosDelPdfDto>> Guardar(TextosDelPdfDto datos) =>
        new GuardarTextosDelPdfManejador(textos, bitacora, unidad).ManejarAsync(new GuardarTextosDelPdf(datos), default);

    private async Task<TextosDelPdfDto> Obtener() =>
        (await new ObtenerTextosDelPdfManejador(textos).ManejarAsync(new ObtenerTextosDelPdf(), default)).Valor;

    [Fact]
    public async Task Sin_configurar_solo_se_muestran_las_observaciones()
    {
        Assert.Equal(SinConfigurar, await Obtener());
        Assert.Equal(SinConfigurar, (await Guardar(SinConfigurar)).Valor);

        // Nada cambió.
        Assert.Equal((0, 0, null), (unidad.Guardados, bitacora.Registros.Count, textos.Guardados));
    }

    [Fact]
    public async Task Se_guardan_limpios_y_queda_en_la_bitacora()
    {
        var dto = (await Guardar(new(
            false, new(true, "  Gracias.\r\nVuelve\tpronto. "), new(false, "Se conserva"), new(false, "  ")))).Valor;

        var esperado = new TextosDelPdfDto(false, new(true, "Gracias.\nVuelve\tpronto."), new(false, "Se conserva"), Oculto);
        Assert.Equal(esperado, dto);
        Assert.Equal(esperado, await Obtener());
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal(
            ("textos-del-pdf.cambiados", "textos-del-pdf", (Guid?)textos.Guardados!.Id), (registro.Accion, registro.Entidad, registro.EntidadId));
        Assert.Equal((SinConfigurar, esperado), (registro.Antes, registro.Despues));

        var id = textos.Guardados.Id;
        await Guardar(esperado with { MostrarObservaciones = true });
        Assert.Equal((id, 2), (textos.Guardados.Id, unidad.Guardados));
    }

    [Fact]
    public async Task Cada_error_va_en_su_campo()
    {
        var error = Assert.IsType<ErrorDeValidacion>((await Guardar(new(
            true, new(true, " "), new(true, new string('x', 2001)), new(false, "a\u0001b")))).Error);

        Assert.Equal(["Escribe el texto o deja de mostrarlo."], error.Errores["fijo.texto"]);
        Assert.Equal(["El texto admite hasta 2000 caracteres."], error.Errores["deContado.texto"]);
        Assert.Equal(["El texto trae un carácter invisible. Bórralo y escríbelo otra vez."], error.Errores["deCredito.texto"]);
        Assert.Null(textos.Guardados);
        Assert.True((await Guardar(new(true, new(true, new string('x', 2000)), null!, null!))).EsExito);
    }

    [Fact]
    public async Task Si_no_se_pudo_guardar_lo_dice()
    {
        unidad = new UnidadDeTrabajoFalsa(new ErrorDeConflicto("Otra persona."));

        Assert.IsType<ErrorDeConflicto>((await Guardar(SinConfigurar with { MostrarObservaciones = false })).Error);
    }

    [Theory]
    [InlineData("PUE", "Contado")]
    [InlineData("PPD", null)]
    public void Lo_que_no_se_muestra_no_va(string metodoPago, string? esperado)
    {
        var suyos = TextosDelPdf.Crear();
        suyos.Cambiar(true, new(false, "Fijo"), new(true, "Contado"), new(false, "Crédito"));

        Assert.Equal(esperado, suyos.Para(metodoPago));
    }
}
