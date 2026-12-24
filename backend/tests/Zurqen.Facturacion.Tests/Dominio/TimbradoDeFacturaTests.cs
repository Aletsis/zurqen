using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Dominio;

/// <summary>RF-FAC-03 a RF-FAC-05 y RF-FAC-11: por qué estados pasa una factura emitida, y cuáles no se pueden saltar.</summary>
public sealed class TimbradoDeFacturaTests
{
    private static readonly DateTimeOffset Ahora = Crear.Ahora;

    private static Factura Rechazada()
    {
        var factura = Crear.Emitida();
        factura.IniciarIntento(Ahora);
        factura.Rechazar("CFDI40148", "Código postal incorrecto.");
        return factura;
    }

    private static Factura VencidaSinTimbre()
    {
        var factura = Crear.Emitida();
        factura.Vencer();
        factura.ConfirmarSinTimbre();
        return factura;
    }

    [Fact]
    public void Al_emitirse_queda_en_turno_por_72_horas()
    {
        var cuenta = Guid.CreateVersion7();
        var factura = Crear.Factura();

        factura.Emitir(Crear.Emision(), cuenta, Ahora);

        Assert.Equal(
            (cuenta, 1, 0, Ahora, Ahora.AddHours(72)),
            (factura.CuentaDePacId, factura.Sellados, factura.Intentos, factura.ProximoIntentoEn, factura.VenceEn));
        Assert.Equal((true, false, false), (factura.EsperaAlPac, factura.SePuedeCambiar, factura.SePuedeCorregir));
    }

    [Theory]
    [InlineData(1, 30)]
    [InlineData(2, 120)]
    [InlineData(3, 600)]
    [InlineData(4, 1800)]
    [InlineData(5, 3600)]
    [InlineData(40, 3600)]
    public void RF_FAC_04_cada_intento_sin_respuesta_espera_mas_hasta_una_hora(int intentos, int segundos)
    {
        var factura = Crear.Emitida();
        for (var i = 0; i < intentos; i++)
        {
            factura.IniciarIntento(Ahora);
        }

        Assert.Equal(Ahora.AddMinutes(2), factura.IntentoEnCursoHasta);
        factura.AplazarIntento("No contestó.", Ahora);

        Assert.Equal(
            (intentos, Ahora.AddSeconds(segundos), null, "No contestó.", null),
            (factura.Intentos, factura.ProximoIntentoEn, factura.IntentoEnCursoHasta, factura.MensajeDelPac, factura.CodigoDelPac));
        Assert.Equal(EstadoDeFactura.PorTimbrar, factura.Estado);
    }

    [Fact]
    public void El_ultimo_intento_es_cuando_vence_y_despues_se_sigue_preguntando()
    {
        var factura = Crear.Emitida();
        var vence = Ahora.AddHours(72);
        factura.IniciarIntento(vence.AddSeconds(-10));
        factura.AplazarIntento("No contestó.", vence.AddSeconds(-10));
        Assert.Equal(vence, factura.ProximoIntentoEn);

        factura.Vencer();
        Assert.Equal((EstadoDeFactura.Vencida, 0, true), (factura.Estado, factura.Intentos, factura.EsperaAlPac));
        Assert.Equal((false, false), (factura.SePuedeCambiar, factura.SePuedeCorregir));
        factura.IniciarIntento(vence);
        factura.AplazarIntento("No contestó.", vence);
        Assert.Equal(vence.AddSeconds(30), factura.ProximoIntentoEn);
    }

    [Fact]
    public void Un_problema_de_la_cuenta_no_cuenta_como_intento()
    {
        var factura = Crear.Emitida();
        factura.IniciarIntento(Ahora);

        factura.SoltarIntento();

        Assert.Equal((0, Ahora, null), (factura.Intentos, factura.ProximoIntentoEn, factura.IntentoEnCursoHasta));
    }

    [Fact]
    public void Timbrada_ya_no_cambia_nunca()
    {
        var factura = Crear.Emitida();
        factura.IniciarIntento(Ahora);
        factura.Timbrar();

        Assert.Equal((EstadoDeFactura.Timbrada, false, null), (factura.Estado, factura.EsperaAlPac, factura.IntentoEnCursoHasta));
        Action[] cambios =
        [
            () => factura.Editar(Crear.Datos()),
            () => factura.Emitir(Crear.Emision(), Guid.CreateVersion7(), Ahora),
            () => factura.IniciarIntento(Ahora),
            factura.Timbrar,
            () => factura.Rechazar("1", "x"),
            () => factura.AplazarIntento("x", Ahora),
            factura.SoltarIntento,
            factura.Vencer,
            factura.ConfirmarSinTimbre,
            () => factura.Reintentar(Ahora),
            () => factura.Descartar("x"),
        ];
        Assert.All(cambios, c => Assert.Throws<InvalidOperationException>(c));
    }

    [Fact]
    public void Rechazada_guarda_por_que_y_los_textos_largos_se_cortan()
    {
        var factura = Crear.Emitida();
        factura.Rechazar(new string('c', 51), new string('m', 1001));

        Assert.Equal((50, 1000), (factura.CodigoDelPac!.Length, factura.MensajeDelPac!.Length));
        Assert.Equal((EstadoDeFactura.Rechazada, false, true), (factura.Estado, factura.EsperaAlPac, factura.SePuedeCorregir));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RF_FAC_11_rechazada_o_vencida_sin_timbre_se_corrige_y_se_emite_con_su_mismo_folio(bool rechazada)
    {
        var factura = rechazada ? Rechazada() : VencidaSinTimbre();
        var datos = Crear.Datos(Crear.Cliente("Corregido"));

        Assert.Throws<InvalidOperationException>(() => factura.Editar(datos));
        Assert.Throws<InvalidOperationException>(() => factura.Editar(datos with { SucursalId = factura.SucursalId }));
        factura.Editar(datos with { SucursalId = factura.SucursalId, SerieId = factura.SerieId });
        Assert.Equal("Corregido", factura.NombreDelCliente);
        Assert.EndsWith(" f12", factura.Busqueda);

        Assert.Throws<InvalidOperationException>(() => factura.Emitir(Crear.Emision(13), Guid.CreateVersion7(), Ahora));
        var otraCuenta = Guid.CreateVersion7();
        var despues = Ahora.AddDays(4);
        factura.Emitir(Crear.Emision(clave: "clave-2"), otraCuenta, despues);

        Assert.Equal(
            (EstadoDeFactura.PorTimbrar, 2, 0, otraCuenta, despues, despues.AddHours(72)),
            (factura.Estado, factura.Sellados, factura.Intentos, factura.CuentaDePacId, factura.ProximoIntentoEn, factura.VenceEn));
        Assert.Equal((null, null), (factura.CodigoDelPac, factura.MensajeDelPac));
    }

    [Fact]
    public void Solo_se_descarta_lo_que_se_sabe_que_no_esta_timbrado()
    {
        var factura = Rechazada();
        factura.Descartar("El cliente canceló su pedido.");

        Assert.Equal(
            (EstadoDeFactura.Descartada, "El cliente canceló su pedido.", "F12"),
            (factura.Estado, factura.MotivoDeDescarte, factura.Emision!.FolioCompleto));
        Assert.False(factura.SePuedeCambiar);

        Assert.Throws<InvalidOperationException>(() => Crear.Factura().Descartar("x"));
        Assert.Throws<InvalidOperationException>(() => Crear.Emitida().Descartar("x"));
        var vencida = Crear.Emitida();
        vencida.Vencer();
        Assert.Throws<InvalidOperationException>(() => vencida.Descartar("x"));
    }

    [Fact]
    public void Reintentar_la_pone_en_turno_ahora()
    {
        var factura = Crear.Emitida();
        factura.IniciarIntento(Ahora);
        factura.AplazarIntento("No contestó.", Ahora);

        factura.Reintentar(Ahora.AddSeconds(5));

        Assert.Equal(Ahora.AddSeconds(5), factura.ProximoIntentoEn);
        Assert.Throws<InvalidOperationException>(() => Rechazada().Reintentar(Ahora));
        Assert.Throws<InvalidOperationException>(Crear.Emitida().ConfirmarSinTimbre);
    }
}
