using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Bitacora;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>Lo que tienen en común guardar la factura de un cliente (RF-FAC-01) y la global (RF-FAC-14).</summary>
public sealed class GuardadoDeFactura(
    IFacturasRepositorio facturas, PresentacionDeFactura presentacion, IBitacora bitacora, IUnidadDeTrabajo unidadDeTrabajo)
{
    public async Task<Resultado<FacturaDto>> CrearAsync(DatosDeFactura datos, CancellationToken ct)
    {
        var nueva = Factura.Crear(datos);
        facturas.Agregar(nueva);
        bitacora.Registrar(
            AccionesDeFacturacion.FacturaCreada,
            AccionesDeFacturacion.EntidadFactura,
            nueva.Id,
            null,
            FacturaEnBitacora.De(nueva));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : await presentacion.DtoAsync(nueva, ct);
    }

    /// <summary>Si nada cambia, no guarda ni registra.</summary>
    /// <param name="esGlobal">De qué tipo la espera quien la edita: una factura no cambia de tipo.</param>
    /// <param name="lugar">La sucursal y la serie capturadas; una que ya tiene folio conserva las suyas.</param>
    /// <param name="preparar">Revisa lo capturado contra la factura guardada.</param>
    public async Task<Resultado<FacturaDto>> EditarAsync(
        Guid id,
        bool esGlobal,
        (Guid? Sucursal, Guid? Serie) lugar,
        Func<Factura, Task<Resultado<DatosDeFactura>>> preparar,
        CancellationToken ct)
    {
        if (await facturas.ObtenerParaCambiarAsync(id, ct) is not { } factura)
        {
            return ErroresDeFacturas.NoExiste();
        }

        if (!factura.SePuedeCambiar)
        {
            return ErroresDeFacturas.NoSePuedeCambiar(factura);
        }

        if (factura.Global is not null != esGlobal)
        {
            return new ErrorDeConflicto(esGlobal
                ? "Esta factura es de un cliente, no es una factura global."
                : "Esta es una factura global: se edita con sus ventas, no con un cliente.");
        }

        if (factura.Emision is { } emision && lugar != (factura.SucursalId, factura.SerieId))
        {
            return ErrorDeValidacion.EnCampo(
                "serieId", $"La factura ya tiene el folio {emision.FolioCompleto}: conserva su sucursal y su serie.");
        }

        var datos = await preparar(factura);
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
