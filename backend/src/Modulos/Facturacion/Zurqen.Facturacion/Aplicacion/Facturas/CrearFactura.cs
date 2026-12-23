using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Bitacora;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>Guarda un borrador nuevo en la empresa activa (RF-FAC-01). No toma folio: eso pasa al timbrar.</summary>
public sealed record CrearFactura(FacturaCapturada Datos);

public sealed class CrearFacturaManejador(
    IFacturasRepositorio facturas,
    PreparacionDeFactura preparacion,
    PresentacionDeFactura presentacion,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<CrearFactura, FacturaDto>
{
    public async Task<Resultado<FacturaDto>> ManejarAsync(CrearFactura comando, CancellationToken ct)
    {
        var datos = await preparacion.PrepararAsync(comando.Datos, null, ct);
        if (datos.Error is { } invalidos)
        {
            return invalidos;
        }

        var nueva = Factura.Crear(datos.Valor);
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
}
