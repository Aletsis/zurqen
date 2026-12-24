using System.Text;
using System.Xml.Linq;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Aplicacion.Cfdi;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Dominio.Bitacora;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Fiscal.Contratos.Cfdi;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Contratos.Certificados;
using Zurqen.Nucleo.Contratos.Empresas;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Contratos.Sucursales;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>
/// Le da folio a un borrador, lo sella y lo deja listo para el PAC (RF-FAC-02). Una rechazada o vencida se sella otra vez con la
/// fecha de hoy y conserva su folio (RF-FAC-11).
/// </summary>
/// <param name="Clave">
/// La Idempotency-Key. Si la misma petición llega dos veces, la segunda responde con la factura ya emitida.
/// </param>
public sealed record EmitirFactura(Guid Id, string? Clave);

public sealed class EmitirFacturaManejador(
    IFacturasRepositorio facturas,
    ICuentasDePacRepositorio cuentas,
    PresentacionDeFactura presentacion,
    IConsultaEmpresa empresa,
    IConsultaSucursales sucursales,
    IHoraDeExpedicion hora,
    IFoliador foliador,
    ISelladorConCsd sellador,
    IReglasDelXml reglas,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj)
    : IManejador<EmitirFactura, FacturaDto>
{
    public async Task<Resultado<FacturaDto>> ManejarAsync(EmitirFactura comando, CancellationToken ct)
    {
        var clave = comando.Clave?.Trim() ?? string.Empty;
        if (clave.Length is 0 or > EmisionDeFactura.LongitudMaximaDeClave)
        {
            return ErrorDeValidacion.EnCampo(
                "Idempotency-Key", "Timbrar exige el encabezado Idempotency-Key, de 1 a 100 caracteres.");
        }

        if (await facturas.ObtenerParaCambiarAsync(comando.Id, ct) is not { } factura)
        {
            return ErroresDeFacturas.NoExiste();
        }

        var anterior = factura.Emision;
        if (anterior?.Clave == clave)
        {
            return await presentacion.DtoAsync(factura, ct);
        }

        if (!factura.SePuedeCambiar)
        {
            return ErroresDeFacturas.NoSePuedeCambiar(factura);
        }

        var cuenta = await cuentas.ObtenerActivaParaEmitirAsync(ct);
        var avisos = await presentacion.AvisosAsync(factura, ct);
        if (avisos.Count > 0)
        {
            return new ErrorDeRegla(string.Join(' ', avisos));
        }

        var antes = FacturaEnBitacora.De(factura);
        var emisor = await empresa.ObtenerEmisorAsync(ct);
        var lugar = (await sucursales.ObtenerAsync(factura.SucursalId, ct))!.CodigoPostal;
        var fecha = await hora.AhoraAsync(lugar, ct)
            ?? throw new InvalidOperationException($"El código postal {lugar} no está en el catálogo, aunque las reglas lo admitieron.");

        var (serie, folio) = (anterior?.Serie, anterior?.Folio ?? 0);
        if (serie is null)
        {
            // Desde aquí, quien facture con la misma serie espera a que esta termine.
            var tomado = await foliador.TomarSiguienteAsync(factura.SerieId, TipoDocumento.Factura, ct);
            if (tomado.Error is { } sinFolio)
            {
                return sinFolio;
            }

            (serie, folio) = (tomado.Valor.Prefijo, tomado.Valor.Folio);
        }

        // Los avisos ya dijeron si faltaba la cuenta.
        factura.Emitir(new EmisionDeFactura(serie, folio, fecha, lugar, clave), cuenta!.Id, reloj.GetUtcNow());
        var cfdi = XmlDelCfdi.Generar(factura, new EmisorDeFactura(emisor.Rfc, emisor.RazonSocial, emisor.RegimenFiscal));
        var sello = await SellarAsync(cfdi, ct);
        if (sello.Error is { } sinSello)
        {
            return sinSello;
        }

        // Lo que se capturó ya se revisó: si el XSD lo rechaza, la falla es nuestra. Sin guardar, no se consume el folio.
        var errores = reglas.Errores(cfdi);
        if (errores.Count > 0)
        {
            throw new InvalidOperationException(
                $"El XML de la factura {factura.Id} no cumple con el XSD del SAT: {string.Join(' ', errores)}");
        }

        facturas.Agregar(Comprobante.Crear(factura.Id, factura.Sellados, sello.Valor.NumeroDeCertificado, Bytes(cfdi)));
        bitacora.Registrar(
            AccionesDeFacturacion.FacturaEmitida,
            AccionesDeFacturacion.EntidadFactura,
            factura.Id,
            antes,
            FacturaEnBitacora.De(factura));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : await presentacion.DtoAsync(factura, ct);
    }

    /// <summary>Le agrega el certificado y el sello. El número del certificado va antes, porque también se firma.</summary>
    private async Task<Resultado<SelloDeCsd>> SellarAsync(XDocument cfdi, CancellationToken ct)
    {
        var comprobante = cfdi.Root!;
        var sello = await sellador.SellarAsync(
            numero =>
            {
                comprobante.SetAttributeValue("NoCertificado", numero);
                return reglas.CadenaOriginal(cfdi);
            },
            ct);
        if (sello.EsExito)
        {
            comprobante.SetAttributeValue("Certificado", sello.Valor.Certificado);
            comprobante.SetAttributeValue("Sello", sello.Valor.Sello);
        }

        return sello;
    }

    /// <summary>En UTF-8 sin marca de orden de bytes ni espacios de más.</summary>
    private static byte[] Bytes(XDocument cfdi) =>
        Encoding.UTF8.GetBytes(
            """<?xml version="1.0" encoding="UTF-8"?>""" + cfdi.ToString(SaveOptions.DisableFormatting));
}
