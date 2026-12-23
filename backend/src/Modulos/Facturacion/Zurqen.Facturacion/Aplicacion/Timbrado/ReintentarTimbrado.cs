using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Dominio.Bitacora;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Facturacion.Aplicacion.Timbrado;

/// <summary>
/// Le pregunta al PAC en la siguiente vuelta del Worker, sin esperar al próximo intento (RF-FAC-04). Si la cuenta estaba detenida, la
/// reanuda: quien lo pide ya compró timbres o arregló su cuenta en el portal del PAC.
/// </summary>
public sealed record ReintentarTimbrado(Guid Id);

public sealed class ReintentarTimbradoManejador(
    IFacturasRepositorio facturas,
    ITimbradoRepositorio timbrado,
    PresentacionDeFactura presentacion,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj)
    : IManejador<ReintentarTimbrado, FacturaDto>
{
    public async Task<Resultado<FacturaDto>> ManejarAsync(ReintentarTimbrado comando, CancellationToken ct)
    {
        if (await facturas.ObtenerParaCambiarAsync(comando.Id, ct) is not { } factura)
        {
            return ErroresDeFacturas.NoExiste();
        }

        if (!factura.EsperaAlPac)
        {
            // Lo más común: el PAC acaba de contestar y la pantalla todavía no lo sabía.
            return new ErrorDeConflicto("La factura ya no espera respuesta del PAC. Vuelve a cargar la página.");
        }

        factura.Reintentar(reloj.GetUtcNow());
        bitacora.Registrar(
            AccionesDeFacturacion.FacturaReintentada,
            AccionesDeFacturacion.EntidadFactura,
            factura.Id,
            despues: TimbradoEnBitacora.De(factura));

        var cuenta = await timbrado.ObtenerCuentaParaCambiarAsync(factura.CuentaDePacId!.Value, ct);
        if (cuenta.MotivoDePausa is { } motivo)
        {
            cuenta.Reanudar();
            bitacora.Registrar(
                AccionesDeFacturacion.PacReanudado,
                AccionesDeFacturacion.EntidadCuentaDePac,
                cuenta.Id,
                new PausaEnBitacora(cuenta.Proveedor, cuenta.Ambiente, motivo),
                new PausaEnBitacora(cuenta.Proveedor, cuenta.Ambiente, null));
        }

        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : await presentacion.DtoAsync(factura, ct);
    }
}
