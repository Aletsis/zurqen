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
            RevisarSucursal(sucursal, guardada),
            RevisarSerie(serie, sucursal, guardada),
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

    private static ErrorDeValidacion? RevisarSucursal(SucursalDeEmpresa? sucursal, Factura? guardada) =>
        sucursal switch
        {
            null => ErrorDeValidacion.EnCampo("sucursalId", "Elige la sucursal que factura."),
            { Activa: false } when guardada?.SucursalId != sucursal.Id =>
                ErrorDeValidacion.EnCampo("sucursalId", $"{sucursal.Nombre} está desactivada. Elige otra sucursal."),
            _ => null,
        };

    private static ErrorDeValidacion? RevisarSerie(SerieDeEmpresa? serie, SucursalDeEmpresa? sucursal, Factura? guardada) =>
        serie switch
        {
            null => ErrorDeValidacion.EnCampo("serieId", "Elige la serie de folios."),
            { TipoDocumento: not TipoDocumento.Factura } =>
                ErrorDeValidacion.EnCampo("serieId", $"La serie {serie.Prefijo} no es de facturas. Elige otra serie."),
            _ when sucursal is not null && serie.SucursalId != sucursal.Id =>
                ErrorDeValidacion.EnCampo("serieId", $"La serie {serie.Prefijo} no es de {sucursal.Nombre}. Elige otra serie."),
            { Activa: false } when guardada?.SerieId != serie.Id =>
                ErrorDeValidacion.EnCampo("serieId", $"La serie {serie.Prefijo} está desactivada. Elige otra serie."),
            _ => null,
        };

    private static ErrorDeValidacion? RevisarCliente(ClienteDeEmpresa? cliente, Factura? guardada) =>
        cliente switch
        {
            null => ErrorDeValidacion.EnCampo("clienteId", "Elige el cliente."),
            { Activo: false } when guardada?.ClienteId != cliente.Id =>
                ErrorDeValidacion.EnCampo("clienteId", $"{cliente.Nombre} está dado de baja. Elige otro cliente."),
            // S3, D8: van en la factura global.
            { DatosFiscales.Rfc: Rfc.PublicoEnGeneral } => ErrorDeValidacion.EnCampo(
                "clienteId", "Las ventas al público en general van en la factura global, que todavía no se hace aquí."),
            _ => null,
        };
}
