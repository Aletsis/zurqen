using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Bitacora;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>
/// Reemplaza un borrador con lo capturado y con los datos de hoy de su cliente y sus productos (RF-FAC-01). Si nada cambia, no
/// guarda ni registra.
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

        if (factura.Emision is not null)
        {
            return ErroresDeFacturas.NoSePuedeCambiar(factura);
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
