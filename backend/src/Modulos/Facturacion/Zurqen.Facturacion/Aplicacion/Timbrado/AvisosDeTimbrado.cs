using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Modulos;

namespace Zurqen.Facturacion.Aplicacion.Timbrado;

/// <summary>Lo que alguien tiene que atender para que se siga timbrando (RF-FAC-11).</summary>
public sealed record ObtenerAvisosDeTimbrado;

/// <param name="PorAtender">Cuántas facturas están rechazadas, vencidas o detenidas por la cuenta del PAC.</param>
/// <param name="Pausas">Por qué está detenida cada cuenta con facturas por timbrar; vacía si todo va normal.</param>
public sealed record AvisosDeTimbradoDto(int PorAtender, IReadOnlyList<string> Pausas);

public interface IAvisosDeTimbradoRepositorio
{
    /// <summary>Las que regresa el listado con <c>porAtender</c>.</summary>
    Task<int> ContarPorAtenderAsync(CancellationToken ct);

    /// <summary>Sin repetir, solo de las cuentas que tienen algo por timbrar.</summary>
    Task<IReadOnlyList<string>> ListarPausasAsync(CancellationToken ct);

    /// <summary>
    /// Cuántas esperan al PAC. Bloquea las cuentas hasta guardar: ninguna factura empieza a emitirse mientras tanto.
    /// </summary>
    Task<int> ContarEnEsperaAsync(CancellationToken ct);
}

public sealed class ObtenerAvisosDeTimbradoManejador(IAvisosDeTimbradoRepositorio avisos)
    : IManejador<ObtenerAvisosDeTimbrado, AvisosDeTimbradoDto>
{
    public async Task<Resultado<AvisosDeTimbradoDto>> ManejarAsync(ObtenerAvisosDeTimbrado consulta, CancellationToken ct) =>
        new AvisosDeTimbradoDto(await avisos.ContarPorAtenderAsync(ct), await avisos.ListarPausasAsync(ct));
}

/// <summary>
/// RF-NUC-13: sin el módulo, el Worker dejaría de preguntar por lo que el PAC pudo haber timbrado ya.
/// </summary>
public sealed class FacturasPorTimbrarAlDesactivar(IAvisosDeTimbradoRepositorio avisos) : IRevisionAlDesactivar
{
    public string Modulo => "facturacion";

    public async Task<string?> MotivoAsync(CancellationToken ct) => await avisos.ContarEnEsperaAsync(ct) switch
    {
        0 => null,
        1 => "Hay 1 factura que todavía espera respuesta del PAC. Desactiva Facturación cuando termine.",
        var n => $"Hay {n} facturas que todavía esperan respuesta del PAC. Desactiva Facturación cuando terminen.",
    };
}
