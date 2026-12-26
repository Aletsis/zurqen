using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Aplicacion.Cfdi;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Aplicacion.Textos;
using Zurqen.Facturacion.Dominio.Bitacora;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Dominio.Textos;
using Zurqen.Fiscal.Contratos.Cfdi;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Contratos.Certificados;
using Zurqen.Nucleo.Contratos.Empresas;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Contratos.Sucursales;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>
/// Le da folio a un borrador, lo sella (salvo que el sello lo ponga el PAC) y lo deja listo para él (RF-FAC-02). Una rechazada o vencida se sella otra vez con la
/// fecha de hoy y conserva su folio (RF-FAC-11).
/// </summary>
/// <param name="Clave">
/// La Idempotency-Key. Si la misma petición llega dos veces, la segunda responde con la factura ya emitida.
/// </param>
public sealed record EmitirFactura(Guid Id, string? Clave);

public sealed class EmitirFacturaManejador(
    IFacturasRepositorio facturas,
    ICuentasDePacRepositorio cuentas,
    IProveedoresDePac proveedores,
    PresentacionDeFactura presentacion,
    IConsultaEmpresa empresa,
    IConsultaSucursales sucursales,
    IHoraDeExpedicion hora,
    IFoliador foliador,
    ISelladorConCsd sellador,
    IReglasDelXml reglas,
    IAlmacenArchivos archivos,
    ITextosDelPdfRepositorio textos,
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

        // Antes del folio, que nadie más puede tomar mientras tanto.
        var impresion = await ImpresionAsync(factura, ct);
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
        var comprobante = proveedores.Buscar(cuenta.Proveedor, cuenta.Ambiente) is IProveedorQueSella proveedor
            ? Comprobante.SinSello(factura.Id, factura.Sellados, Bytes(cfdi), proveedor.Solicitud(cfdi), impresion)
            : await SelladoAsync(factura, cfdi, impresion, ct);
        if (comprobante.Error is { } sinSello)
        {
            return sinSello;
        }

        // Lo que se capturó ya se revisó: si el XSD lo rechaza, la falla es nuestra. Sin guardar, no se consume el folio.
        var errores = reglas.Errores(comprobante.Valor.Solicitud is null ? cfdi : ConSelloDeRelleno(cfdi));
        if (errores.Count > 0)
        {
            throw new InvalidOperationException(
                $"El XML de la factura {factura.Id} no cumple con el XSD del SAT: {string.Join(' ', errores)}");
        }

        facturas.Agregar(comprobante.Valor);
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
    private async Task<Resultado<Comprobante>> SelladoAsync(
        Factura factura, XDocument cfdi, ImpresionDelComprobante impresion, CancellationToken ct)
    {
        var comprobante = cfdi.Root!;
        var sello = await sellador.SellarAsync(
            numero =>
            {
                comprobante.SetAttributeValue("NoCertificado", numero);
                return reglas.CadenaOriginal(cfdi);
            },
            ct);
        if (sello.Error is { } error)
        {
            return error;
        }

        comprobante.SetAttributeValue("Certificado", sello.Valor.Certificado);
        comprobante.SetAttributeValue("Sello", sello.Valor.Sello);
        return Comprobante.Crear(factura.Id, factura.Sellados, sello.Valor.NumeroDeCertificado, Bytes(cfdi), impresion);
    }

    /// <summary>Lo de hoy: cambiarlo después no altera el PDF de esta (RF-FAC-13).</summary>
    private async Task<ImpresionDelComprobante> ImpresionAsync(Factura factura, CancellationToken ct)
    {
        var configurados = await textos.ObtenerAsync(ct) ?? TextosDelPdf.Crear();
        return new ImpresionDelComprobante(
            await CopiarLogotipoAsync(ct), configurados.MostrarObservaciones, configurados.Para(factura.MetodoPago));
    }

    /// <summary>
    /// Guarda el logotipo de hoy para el PDF (S3, D11): el Núcleo borra el anterior cuando cambia. Su nombre sale del contenido,
    /// así que todas las facturas con el mismo logotipo comparten un archivo, y si no se llega a emitir no estorba.
    /// </summary>
    private async Task<string?> CopiarLogotipoAsync(CancellationToken ct)
    {
        if (await empresa.ObtenerLogotipoAsync(ct) is not { } logotipo)
        {
            return null;
        }

        var clave = $"facturas/logotipos/{Convert.ToHexStringLower(SHA256.HashData(logotipo.Contenido))}.{logotipo.Extension}";
        await archivos.GuardarAsync(clave, logotipo.Contenido, ct);
        return clave;
    }

    /// <summary>Una copia para el XSD, que exige los tres datos que pondrá el PAC.</summary>
    private static XDocument ConSelloDeRelleno(XDocument cfdi)
    {
        var copia = new XDocument(cfdi);
        copia.Root!.SetAttributeValue("NoCertificado", new string('0', 20));
        copia.Root.SetAttributeValue("Certificado", "AA==");
        copia.Root.SetAttributeValue("Sello", "AA==");
        return copia;
    }

    /// <summary>En UTF-8 sin marca de orden de bytes ni espacios de más.</summary>
    private static byte[] Bytes(XDocument cfdi) =>
        Encoding.UTF8.GetBytes(
            """<?xml version="1.0" encoding="UTF-8"?>""" + cfdi.ToString(SaveOptions.DisableFormatting));
}
