using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Bitacora;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>
/// Borra un borrador, que no tiene folio ni validez fiscal (RF-FAC-01). Cómo era queda en la bitácora.
/// </summary>
public sealed record EliminarFactura(Guid Id);

public sealed class EliminarFacturaManejador(
    IFacturasRepositorio facturas, IBitacora bitacora, IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<EliminarFactura, SinContenido>
{
    public async Task<Resultado<SinContenido>> ManejarAsync(EliminarFactura comando, CancellationToken ct)
    {
        if (await facturas.ObtenerParaCambiarAsync(comando.Id, ct) is not { } factura)
        {
            return ErroresDeFacturas.NoExiste();
        }

        if (factura.Emision is not null)
        {
            return factura.SePuedeCorregir
                ? new ErrorDeConflicto(
                    $"La factura ya tiene el folio {factura.Emision.FolioCompleto} y no se elimina. Si no se va a timbrar, descártala.")
                : ErroresDeFacturas.NoSePuedeCambiar(factura);
        }

        facturas.Eliminar(factura);
        bitacora.Registrar(
            AccionesDeFacturacion.FacturaEliminada,
            AccionesDeFacturacion.EntidadFactura,
            factura.Id,
            FacturaEnBitacora.De(factura));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : SinContenido.Valor;
    }
}
