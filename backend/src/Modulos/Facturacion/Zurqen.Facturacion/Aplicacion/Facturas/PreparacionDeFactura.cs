using Zurqen.Comercial.Contratos.Clientes;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Contratos.Sucursales;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>
/// Revisa una factura capturada y la deja lista para guardarse (RF-FAC-01). Lo que ya no está activo no se puede elegir, pero
/// un borrador que ya lo tenía se sigue pudiendo editar.
/// </summary>
public sealed class PreparacionDeFactura(
    IConsultaSucursales sucursales, IConsultaSeries series, IConsultaClientes clientes, PreparacionDePartidas partidas)
{
    /// <param name="guardada">La factura que se edita; null si es nueva.</param>
    public async Task<Resultado<DatosDeFactura>> PrepararAsync(FacturaCapturada datos, Factura? guardada, CancellationToken ct)
    {
        var sucursal = datos.SucursalId is { } sucursalId ? await sucursales.ObtenerAsync(sucursalId, ct) : null;
        var serie = datos.SerieId is { } serieId ? await series.ObtenerAsync(serieId, ct) : null;
        var cliente = datos.ClienteId is { } clienteId ? await clientes.ObtenerAsync(clienteId, ct) : null;
        var condiciones = CondicionesDeFactura.Crear(datos.UsoCfdi, datos.MetodoPago, datos.FormaPago, datos.Observaciones);
        var preparadas = await partidas.PrepararAsync(
            new PartidasPorPreparar(
                datos.Partidas,
                datos.Descuento,
                cliente is null ? null : ClienteDeFactura.De(cliente).Receptor?.Rfc,
                datos.QuitarRetencionDeIsr),
            guardada,
            ct);

        return ErrorDeValidacion.Unir(
            LugarDeFactura.RevisarSucursal(sucursal, guardada),
            LugarDeFactura.RevisarSerie(serie, sucursal, guardada),
            RevisarCliente(cliente, guardada),
            condiciones.Error,
            preparadas.Error) is { } error
            ? error
            : new DatosDeFactura(
                sucursal!.Id,
                serie!.Id,
                ClienteDeFactura.De(cliente!),
                condiciones.Valor,
                preparadas.Valor.Partidas,
                preparadas.Valor.Documento,
                datos.QuitarRetencionDeIsr && preparadas.Valor.TocaIsr,
                preparadas.Valor.Descuento);
    }

    private static ErrorDeValidacion? RevisarCliente(ClienteDeEmpresa? cliente, Factura? guardada) =>
        cliente switch
        {
            null => ErrorDeValidacion.EnCampo("clienteId", "Elige el cliente."),
            { Activo: false } when guardada?.ClienteId != cliente.Id =>
                ErrorDeValidacion.EnCampo("clienteId", $"{cliente.Nombre} está dado de baja. Elige otro cliente."),
            // S3, D8: van en la factura global.
            { DatosFiscales.Rfc: Rfc.PublicoEnGeneral } => ErrorDeValidacion.EnCampo(
                "clienteId", "Las ventas al público en general van en una factura global: hazla en Facturas › Factura global."),
            _ => null,
        };
}
