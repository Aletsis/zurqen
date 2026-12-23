using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>Los importes de lo que se está capturando, sin guardar nada (RF-FIS-02).</summary>
/// <param name="FacturaId">El borrador que se edita, si lo hay: admite sus precios y sus productos dados de baja.</param>
public sealed record CalcularFactura(Guid? FacturaId, IReadOnlyList<PartidaCapturada?>? Partidas);

/// <param name="Importes">El de cada partida, antes de impuestos y en su orden.</param>
public sealed record FacturaCalculadaDto(IReadOnlyList<string> Importes, TotalesDto Totales);

public sealed class CalcularFacturaManejador(IFacturasRepositorio facturas, PreparacionDePartidas preparacion)
    : IManejador<CalcularFactura, FacturaCalculadaDto>
{
    public async Task<Resultado<FacturaCalculadaDto>> ManejarAsync(CalcularFactura comando, CancellationToken ct)
    {
        var guardada = comando.FacturaId is { } id ? await facturas.ObtenerAsync(id, ct) : null;
        return (await preparacion.PrepararAsync(comando.Partidas, guardada, ct)).Mapear(p => new FacturaCalculadaDto(
            [.. p.Documento.Partidas.Select(c => MontoEnTexto.Escribir(c.Importe))], TotalesDto.De(p.Documento)));
    }
}
