using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Bitacora;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>
/// Da por terminada una factura con folio que el PAC no timbró y que ya no se va a emitir (RF-FAC-11). Conserva su folio, para que
/// el hueco se explique solo.
/// </summary>
public sealed record DescartarFactura(Guid Id, string? Motivo);

/// <param name="Motivo">Por qué no se timbra, de 1 a 500 caracteres.</param>
public sealed record DescarteCapturado(string? Motivo);

/// <summary>El descarte en la bitácora.</summary>
public sealed record DescarteEnBitacora(EstadoDeFactura Estado, string? Folio, string? Motivo)
{
    internal static DescarteEnBitacora De(Factura f) => new(f.Estado, f.Emision?.FolioCompleto, f.MotivoDeDescarte);
}

public sealed class DescartarFacturaManejador(
    IFacturasRepositorio facturas, PresentacionDeFactura presentacion, IBitacora bitacora, IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<DescartarFactura, FacturaDto>
{
    public async Task<Resultado<FacturaDto>> ManejarAsync(DescartarFactura comando, CancellationToken ct)
    {
        var motivo = comando.Motivo?.Trim() ?? string.Empty;
        if (motivo.Length is 0 or > Factura.LongitudMaximaDelDescarte)
        {
            return ErrorDeValidacion.EnCampo(
                "motivo", $"Escribe por qué se descarta, en hasta {Factura.LongitudMaximaDelDescarte} caracteres.");
        }

        if (await facturas.ObtenerParaCambiarAsync(comando.Id, ct) is not { } factura)
        {
            return ErroresDeFacturas.NoExiste();
        }

        if (!factura.SePuedeCorregir)
        {
            return factura.Emision is null
                ? new ErrorDeConflicto("Un borrador no se descarta: elimínalo.")
                : ErroresDeFacturas.NoSePuedeCambiar(factura);
        }

        var antes = DescarteEnBitacora.De(factura);
        factura.Descartar(motivo);
        bitacora.Registrar(
            AccionesDeFacturacion.FacturaDescartada,
            AccionesDeFacturacion.EntidadFactura,
            factura.Id,
            antes,
            DescarteEnBitacora.De(factura));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : await presentacion.DtoAsync(factura, ct);
    }
}
