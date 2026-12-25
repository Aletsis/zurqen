using Zurqen.Comercial.Contratos.Clientes;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Facturas;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>Los importes de lo que se está capturando, sin guardar nada (RF-FIS-02).</summary>
/// <param name="FacturaId">El borrador que se edita, si lo hay: admite sus precios y sus productos dados de baja.</param>
/// <param name="ClienteId">De él dependen las retenciones; sin cliente se calcula sin ellas (RF-FIS-03).</param>
/// <param name="QuitarRetencionDeIsr">Sin la retención de ISR, aunque le toque.</param>
/// <param name="Descuento">Sobre el total (RF-FAC-12).</param>
public sealed record CalcularFactura(
    Guid? FacturaId,
    IReadOnlyList<PartidaCapturada?>? Partidas,
    Guid? ClienteId = null,
    bool QuitarRetencionDeIsr = false,
    DescuentoCapturado? Descuento = null);

/// <param name="Importes">El de cada partida, antes de descuentos e impuestos y en su orden.</param>
/// <param name="TocaRetencionDeIsr">Le toca retención de ISR, aunque la hayan quitado: solo entonces se puede quitar.</param>
public sealed record FacturaCalculadaDto(IReadOnlyList<string> Importes, TotalesDto Totales, bool TocaRetencionDeIsr);

public sealed class CalcularFacturaManejador(
    IFacturasRepositorio facturas, IConsultaClientes clientes, PreparacionDePartidas preparacion)
    : IManejador<CalcularFactura, FacturaCalculadaDto>
{
    public async Task<Resultado<FacturaCalculadaDto>> ManejarAsync(CalcularFactura comando, CancellationToken ct)
    {
        var guardada = comando.FacturaId is { } id ? await facturas.ObtenerAsync(id, ct) : null;
        var cliente = comando.ClienteId is { } clienteId ? await clientes.ObtenerAsync(clienteId, ct) : null;
        var preparadas = await preparacion.PrepararAsync(
            new PartidasPorPreparar(
                comando.Partidas,
                comando.Descuento,
                cliente is null ? null : ClienteDeFactura.De(cliente).Receptor?.Rfc,
                comando.QuitarRetencionDeIsr),
            guardada,
            ct);
        return preparadas.Mapear(p => new FacturaCalculadaDto(
            [.. p.Documento.Partidas.Select(c => MontoEnTexto.Escribir(c.Importe))], TotalesDto.De(p.Documento), p.TocaIsr));
    }
}
