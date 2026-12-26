using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>
/// Reemplaza un borrador con lo capturado y con los datos de hoy de su cliente y sus productos (RF-FAC-01). También corrige una
/// rechazada o vencida, que conserva su folio y por eso su sucursal y su serie (RF-FAC-11). Si nada cambia, no guarda ni registra.
/// </summary>
public sealed record EditarFactura(Guid Id, FacturaCapturada Datos);

public sealed class EditarFacturaManejador(PreparacionDeFactura preparacion, GuardadoDeFactura guardado)
    : IManejador<EditarFactura, FacturaDto>
{
    public Task<Resultado<FacturaDto>> ManejarAsync(EditarFactura comando, CancellationToken ct) =>
        guardado.EditarAsync(
            comando.Id,
            esGlobal: false,
            (comando.Datos.SucursalId, comando.Datos.SerieId),
            guardada => preparacion.PrepararAsync(comando.Datos, guardada, ct),
            ct);
}
