using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>Guarda un borrador de factura global (RF-FAC-14). Desde aquí sus ventas quedan apartadas para ella.</summary>
public sealed record CrearFacturaGlobal(FacturaGlobalCapturada Datos);

public sealed class CrearFacturaGlobalManejador(PreparacionDeFacturaGlobal preparacion, GuardadoDeFactura guardado)
    : IManejador<CrearFacturaGlobal, FacturaDto>
{
    public async Task<Resultado<FacturaDto>> ManejarAsync(CrearFacturaGlobal comando, CancellationToken ct)
    {
        var datos = await preparacion.PrepararAsync(comando.Datos, null, ct);
        return datos.Error is { } invalidos ? invalidos : await guardado.CrearAsync(datos.Valor, ct);
    }
}

/// <summary>Reemplaza una factura global sin timbrar con lo capturado, con las mismas reglas que las demás (RF-FAC-11).</summary>
public sealed record EditarFacturaGlobal(Guid Id, FacturaGlobalCapturada Datos);

public sealed class EditarFacturaGlobalManejador(PreparacionDeFacturaGlobal preparacion, GuardadoDeFactura guardado)
    : IManejador<EditarFacturaGlobal, FacturaDto>
{
    public Task<Resultado<FacturaDto>> ManejarAsync(EditarFacturaGlobal comando, CancellationToken ct) =>
        guardado.EditarAsync(
            comando.Id,
            esGlobal: true,
            (comando.Datos.SucursalId, comando.Datos.SerieId),
            guardada => preparacion.PrepararAsync(comando.Datos, guardada, ct),
            ct);
}

/// <summary>Los totales de unas ventas, sin guardar nada (RF-FIS-02).</summary>
public sealed record CalcularFacturaGlobal(IReadOnlyList<VentaCapturada?>? Ventas);

public sealed class CalcularFacturaGlobalManejador(PreparacionDeFacturaGlobal preparacion)
    : IManejador<CalcularFacturaGlobal, TotalesDto>
{
    public Task<Resultado<TotalesDto>> ManejarAsync(CalcularFacturaGlobal comando, CancellationToken ct) =>
        Task.FromResult(preparacion.PrepararVentas(comando.Ventas).Mapear(v => TotalesDto.De(v.Documento)));
}
