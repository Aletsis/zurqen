using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>Guarda un borrador nuevo en la empresa activa (RF-FAC-01). No toma folio: eso pasa al timbrar.</summary>
public sealed record CrearFactura(FacturaCapturada Datos);

public sealed class CrearFacturaManejador(PreparacionDeFactura preparacion, GuardadoDeFactura guardado)
    : IManejador<CrearFactura, FacturaDto>
{
    public async Task<Resultado<FacturaDto>> ManejarAsync(CrearFactura comando, CancellationToken ct)
    {
        var datos = await preparacion.PrepararAsync(comando.Datos, null, ct);
        return datos.Error is { } invalidos ? invalidos : await guardado.CrearAsync(datos.Valor, ct);
    }
}
