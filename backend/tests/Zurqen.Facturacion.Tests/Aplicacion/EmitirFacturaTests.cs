using System.Text;
using System.Xml.Linq;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Dominio.Bitacora;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Dominio.Textos;
using Zurqen.Facturacion.Tests.Soporte;
using Zurqen.Nucleo.Contratos.Empresas;

namespace Zurqen.Facturacion.Tests.Aplicacion;

/// <summary>RF-FAC-02: de borrador a factura con folio, sellada y lista para el PAC.</summary>
public sealed class EmitirFacturaTests
{
    private readonly Escenario e = new();

    private async Task<Guid> Borrador() => (await e.CrearAsync(e.Captura())).Valor.Id;

    private void SigueEnBorrador()
    {
        Assert.Empty(e.Facturas.Comprobantes);
        Assert.Equal(1, e.Unidad.Guardados);
        Assert.Single(e.Bitacora.Registros);
    }

    [Fact]
    public async Task Toma_folio_sella_y_guarda_todo_junto()
    {
        var id = await Borrador();

        var dto = (await e.EmitirAsync(id)).Valor;

        Assert.Equal(
            (EstadoDeFactura.PorTimbrar, new EmisionDto("F1", e.Hora!.Value)), (dto.Estado, dto.Emision));
        Assert.Empty(dto.Avisos);
        Assert.Equal("64000", e.HoraPedidaDe);
        Assert.Equal(2, e.Unidad.Guardados);
        var comprobante = Assert.Single(e.Facturas.Comprobantes);
        Assert.Equal((id, "30001000000500003416"), (comprobante.FacturaId, comprobante.NumeroDeCertificado));

        var texto = Encoding.UTF8.GetString(comprobante.Xml);
        Assert.StartsWith("""<?xml version="1.0" encoding="UTF-8"?><cfdi:Comprobante """, texto);
        var xml = XDocument.Parse(texto);
        Assert.Equal(
            ("F", "1", "2026-12-21T20:59:59", "Q0VS", "U0VMTE8="),
            (Atributo(xml, "Serie"), Atributo(xml, "Folio"), Atributo(xml, "Fecha"), Atributo(xml, "Certificado"), Atributo(xml, "Sello")));
        // Lo que se firmó es lo que se guardó.
        Assert.Equal(e.Cadena, ReglasFalsasDelXml.Reales.CadenaOriginal(xml));
        Assert.Contains("|30001000000500003416|", e.Cadena);
        Assert.Contains("|ABC010101AB1|ABC|601|", e.Cadena);

        var registro = e.Bitacora.Registros[1];
        Assert.Equal(
            (AccionesDeFacturacion.FacturaEmitida, AccionesDeFacturacion.EntidadFactura, (Guid?)id),
            (registro.Accion, registro.Entidad, registro.EntidadId));
        var antes = Assert.IsType<FacturaEnBitacora>(registro.Antes);
        var despues = Assert.IsType<FacturaEnBitacora>(registro.Despues);
        Assert.Equal((EstadoDeFactura.Borrador, null, null), (antes.Estado, antes.Folio, antes.FechaDeExpedicion));
        Assert.Equal((EstadoDeFactura.PorTimbrar, "F1", e.Hora), (despues.Estado, despues.Folio, despues.FechaDeExpedicion));
        Assert.NotEqual(antes with { Estado = despues.Estado }, despues);
    }

    [Fact]
    public async Task RF_FAC_06_guarda_una_copia_del_logotipo_de_ese_dia()
    {
        var sinLogotipo = await Borrador();
        await e.EmitirAsync(sinLogotipo);
        Assert.Null(e.Facturas.Comprobantes[0].Logotipo);
        Assert.Empty(e.Archivos.Guardados);

        foreach (var (contenido, extension) in new[] { ("uno", "png"), ("uno", "png"), ("dos", "jpg") })
        {
            e.Logotipo = new LogotipoDeEmpresa(Encoding.UTF8.GetBytes(contenido), extension);
            await e.EmitirAsync((await e.CrearAsync(e.Captura())).Valor.Id, Guid.NewGuid().ToString());
        }

        var claves = e.Facturas.Comprobantes.Skip(1).Select(c => c.Logotipo!).ToList();
        Assert.Equal(claves[0], claves[1]);
        Assert.Matches(@"\Afacturas/logotipos/[0-9a-f]{64}\.png\z", claves[0]);
        Assert.EndsWith(".jpg", claves[2]);
        Assert.Equal("uno", Encoding.UTF8.GetString(e.Archivos.Guardados[claves[0]]));
        Assert.Equal("dos", Encoding.UTF8.GetString(e.Archivos.Guardados[claves[2]]));
    }

    [Fact]
    public async Task RF_FAC_13_guarda_una_copia_de_los_textos_de_ese_dia()
    {
        await e.EmitirAsync(await Borrador());
        var (contado, credito) = (new TextoDelPdf(true, "De contado"), new TextoDelPdf(true, "A crédito"));
        e.Textos.Guardados = TextosDelPdf.Crear();
        e.Textos.Guardados.Cambiar(false, new TextoDelPdf(true, "Gracias"), contado, credito);
        await e.EmitirAsync(await Borrador(), "clave-2");
        var aCredito = await e.CrearAsync(e.Captura() with { MetodoPago = "PPD", FormaPago = "99" });
        await e.EmitirAsync(aCredito.Valor.Id, "clave-3");

        Assert.Equal(
            [(true, null), (false, "De contado\n\nGracias"), (false, "A crédito\n\nGracias")],
            e.Facturas.Comprobantes.Select(c => (c.ConObservaciones, c.Textos)));
    }

    [Fact]
    public async Task RF_FAC_06_con_un_PAC_que_sella_tambien_se_guarda_el_logotipo()
    {
        e.Cuentas.Guardadas.Clear();
        e.Cuentas.Agregar(Crear.Cuenta(proveedor: "Facturama"));
        e.Logotipo = new LogotipoDeEmpresa([1], "png");

        await e.EmitirAsync(await Borrador());

        Assert.Equal(Assert.Single(e.Archivos.Guardados).Key, e.Facturas.Comprobantes[0].Logotipo);
    }

    [Fact]
    public async Task Si_no_se_puede_guardar_el_logotipo_no_se_emite_ni_se_toma_folio()
    {
        var id = await Borrador();
        (e.Logotipo, e.Archivos.Falla) = (new LogotipoDeEmpresa([1], "png"), true);

        await Assert.ThrowsAsync<IOException>(() => e.EmitirAsync(id));

        Assert.Equal(0, e.FoliosTomados);
        SigueEnBorrador();
    }

    private static string Atributo(XDocument xml, string nombre) => xml.Root!.Attribute(nombre)!.Value;

    [Fact]
    public async Task RF_FAC_11_una_rechazada_se_sella_otra_vez_con_su_folio_y_el_PAC_de_hoy()
    {
        var id = await Borrador();
        await e.EmitirAsync(id);
        var factura = e.Facturas.Guardadas[0];
        factura.Rechazar("1", "x");
        e.Cuentas.Guardadas[0].Desactivar();
        e.Cuentas.Agregar(Crear.Cuenta());
        e.Hora = new DateTime(2026, 12, 22, 9, 0, 0);

        var dto = (await e.EmitirAsync(id, "clave-2")).Valor;

        Assert.Equal((EstadoDeFactura.PorTimbrar, new EmisionDto("F1", e.Hora.Value)), (dto.Estado, dto.Emision));
        Assert.Equal((1, e.Cuentas.Guardadas[1].Id), (e.FoliosTomados, factura.CuentaDePacId));
        Assert.Equal([1, 2], e.Facturas.Comprobantes.Select(c => c.Numero));
        Assert.Contains("2026-12-22T09:00:00", Encoding.UTF8.GetString(e.Facturas.Comprobantes[1].Xml));
        Assert.Equal(EstadoDeFactura.Rechazada, Assert.IsType<FacturaEnBitacora>(e.Bitacora.Registros[2].Antes).Estado);
    }

    [Fact]
    public async Task Repetir_la_peticion_regresa_la_misma_factura_sin_tomar_otro_folio()
    {
        var id = await Borrador();
        var primera = (await e.EmitirAsync(id, " clave-1 ")).Valor;
        // Aunque algo haya cambiado después.
        e.ErrorDelCsd = new ErrorDeRegla("El CSD ya venció.");

        var segunda = (await e.EmitirAsync(id)).Valor;

        Assert.Equivalent(primera, segunda, strict: true);
        Assert.Equal((1, 2), (e.FoliosTomados, e.Unidad.Guardados));
        Assert.Single(e.Facturas.Comprobantes);
        Assert.Equal(2, e.Bitacora.Registros.Count);
    }

    [Fact]
    public async Task Ya_emitida_no_se_emite_otra_vez_ni_se_edita_ni_se_elimina()
    {
        var id = await Borrador();
        await e.EmitirAsync(id);

        Error?[] errores =
        [
            (await e.EmitirAsync(id, "otra")).Error,
            (await e.EditarAsync(id, e.Captura())).Error,
            (await e.EliminarAsync(id)).Error,
        ];

        Assert.All(errores, error => Assert.Equal(
            "La factura ya se emitió con el folio F1 y no se puede cambiar.", Assert.IsType<ErrorDeConflicto>(error).Mensaje));
        Assert.Single(e.Facturas.Guardadas);
        Assert.Equal((1, 2), (e.FoliosTomados, e.Unidad.Guardados));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData(101)]
    public async Task Exige_la_clave_de_idempotencia(object? clave)
    {
        var id = await Borrador();

        var error = (await e.EmitirAsync(id, clave is int n ? new string('a', n) : (string?)clave)).Error;

        Assert.Equal(
            ["Timbrar exige el encabezado Idempotency-Key, de 1 a 100 caracteres."],
            Assert.IsType<ErrorDeValidacion>(error).Errores["Idempotency-Key"]);
        SigueEnBorrador();
        Assert.True((await e.EmitirAsync(id, new string('a', 100))).EsExito);
    }

    [Fact]
    public async Task Con_avisos_no_se_emite_y_se_dicen_todos()
    {
        var id = await Borrador();
        e.ErrorDelCsd = new ErrorDeRegla("La empresa no tiene CSD.");
        e.ErrorDeLasReglas = ErrorDeValidacion.EnCampo("formaPago", "La forma de pago no está vigente.");

        var error = (await e.EmitirAsync(id)).Error;

        Assert.Equal(
            "La empresa no tiene CSD. La forma de pago no está vigente.", Assert.IsType<ErrorDeRegla>(error).Mensaje);
        Assert.Equal(0, e.FoliosTomados);
        SigueEnBorrador();
    }

    [Fact]
    public async Task Las_reglas_se_revisan_en_la_fecha_del_lugar_de_expedicion()
    {
        e.Hora = new DateTime(2027, 1, 1, 0, 30, 0);
        await Borrador();
        Assert.Equal(new DateOnly(2027, 1, 1), e.Revisado!.Fecha);

        e.Hora = null;
        await Borrador();
        Assert.Equal(new DateOnly(2026, 12, 21), e.Revisado!.Fecha);
    }

    [Fact]
    public async Task Sin_hora_folio_ni_sello_no_se_guarda()
    {
        e.ErrorDelFolio = new ErrorDeConflicto("La serie está desactivada.");
        Assert.Same(e.ErrorDelFolio, (await e.EmitirAsync(await Borrador())).Error);
        SigueEnBorrador();

        var otro = new Escenario { ErrorDelSello = new ErrorDeRegla("El CSD ya venció.") };
        var id = (await otro.CrearAsync(otro.Captura())).Valor.Id;
        Assert.Same(otro.ErrorDelSello, (await otro.EmitirAsync(id)).Error);
        Assert.Empty(otro.Facturas.Comprobantes);
        Assert.Equal(1, otro.Unidad.Guardados);

        e.Hora = null;
        var falla = await Assert.ThrowsAsync<InvalidOperationException>(async () => await e.EmitirAsync(await Borrador()));
        Assert.Equal("El código postal 64000 no está en el catálogo, aunque las reglas lo admitieron.", falla.Message);
        Assert.Empty(e.Facturas.Comprobantes);
    }

    [Fact]
    public async Task Si_el_XSD_lo_rechaza_la_falla_es_nuestra_y_no_se_guarda()
    {
        var id = await Borrador();
        e.ReglasDelXml.Rechazo = ["Falta el Sello.", "Sobra algo."];

        var falla = await Assert.ThrowsAsync<InvalidOperationException>(() => e.EmitirAsync(id));

        Assert.Equal($"El XML de la factura {id} no cumple con el XSD del SAT: Falta el Sello. Sobra algo.", falla.Message);
        SigueEnBorrador();
    }

    [Fact]
    public async Task Un_conflicto_al_guardar_se_informa_y_la_que_no_existe_es_404()
    {
        var id = await Borrador();
        var conflicto = new ErrorDeConflicto("Alguien más la cambió.");
        e.Unidad = new UnidadDeTrabajoFalsa(conflicto);

        Assert.Same(conflicto, (await e.EmitirAsync(id)).Error);
        Assert.Equal(
            "La factura no existe.",
            Assert.IsType<ErrorNoEncontrado>((await e.EmitirAsync(Guid.CreateVersion7())).Error).Mensaje);
    }

    [Fact]
    public async Task Si_el_sello_lo_pone_el_PAC_no_hace_falta_CSD_y_se_guarda_lo_que_se_le_mandara()
    {
        var id = await Borrador();
        e.Cuentas.Guardadas[0].Desactivar();
        e.Cuentas.Agregar(Crear.Cuenta(proveedor: "Facturama"));
        e.ErrorDelCsd = new ErrorDeRegla("La empresa no tiene CSD.");
        e.ErrorDelSello = e.ErrorDelCsd;

        var dto = (await e.EmitirAsync(id)).Valor;

        Assert.Equal((EstadoDeFactura.PorTimbrar, "Facturama"), (dto.Estado, dto.Pac!.Nombre));
        var comprobante = Assert.Single(e.Facturas.Comprobantes);
        Assert.Equal((id, 1, null), (comprobante.FacturaId, comprobante.Numero, comprobante.NumeroDeCertificado));
        var cfdi = XDocument.Parse(Encoding.UTF8.GetString(comprobante.Xml)).Root!;
        Assert.All(["Sello", "Certificado", "NoCertificado"], a => Assert.Null(cfdi.Attribute(a)));
        Assert.Contains("\"Folio\":\"1\",\"Date\":\"2026-12-21T20:59:59\"", Encoding.UTF8.GetString(comprobante.Solicitud!));
        Assert.Null(e.Cadena);
    }

    [Fact]
    public async Task Aunque_el_sello_lo_ponga_el_PAC_el_XSD_se_revisa()
    {
        var id = await Borrador();
        e.Cuentas.Guardadas[0].Desactivar();
        e.Cuentas.Agregar(Crear.Cuenta(proveedor: "Facturama"));
        e.ReglasDelXml.Rechazo = ["Sobra algo."];

        await Assert.ThrowsAsync<InvalidOperationException>(() => e.EmitirAsync(id));

        SigueEnBorrador();
    }
}
