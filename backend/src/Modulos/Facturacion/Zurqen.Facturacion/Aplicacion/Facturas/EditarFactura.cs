using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Bitacora;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>
/// Reemplaza un borrador con lo capturado y con los datos de hoy de su cliente y sus productos (RF-FAC-01). También corrige una
/// rechazada o vencida, que conserva su folio y por eso su sucursal y su serie (RF-FAC-11). Si nada cambia, no guarda ni registra.
/// </summary>
public sealed record EditarFactura(Guid Id, FacturaCapturada Datos);

public sealed class EditarFacturaManejador(
    IFacturasRepositorio facturas,
    PreparacionDeFactura preparacion,
    PresentacionDeFactura presentacion,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<EditarFactura, FacturaDto>
{
    public async Task<Resultado<FacturaDto>> ManejarAsync(EditarFactura comando, CancellationToken ct)
    {
        if (await facturas.ObtenerParaCambiarAsync(comando.Id, ct) is not { } factura)
        {
            return ErroresDeFacturas.NoExiste();
        }

        if (!factura.SePuedeCambiar)
        {
            return ErroresDeFacturas.NoSePuedeCambiar(factura);
        }

        if (factura.Emision is { } emision
            && (comando.Datos.SucursalId, comando.Datos.SerieId) != (factura.SucursalId, factura.SerieId))
        {
            return ErrorDeValidacion.EnCampo(
                "serieId", $"La factura ya tiene el folio {emision.FolioCompleto}: conserva su sucursal y su serie.");
        }

        var datos = await preparacion.PrepararAsync(comando.Datos, factura, ct);
        if (datos.Error is { } invalidos)
        {
            return invalidos;
        }

        var antes = FacturaEnBitacora.De(factura);
        factura.Editar(datos.Valor);
        var despues = FacturaEnBitacora.De(factura);
        if (antes != despues)
        {
            bitacora.Registrar(
                AccionesDeFacturacion.FacturaEditada, AccionesDeFacturacion.EntidadFactura, factura.Id, antes, despues);
            var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
            if (guardado.Error is { } error)
            {
                return error;
            }
        }

        return await presentacion.DtoAsync(factura, ct);
    }
}
