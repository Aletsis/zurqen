using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Contratos.Sucursales;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>Facturas de la empresa activa, de la más reciente a la más antigua (RF-FAC-01).</summary>
/// <param name="Buscar">Palabras que deben aparecer en los nombres o el RFC del cliente, sin importar acentos.</param>
/// <param name="PorAtender">Solo las rechazadas, las vencidas y las detenidas por la cuenta del PAC (RF-FAC-11).</param>
public sealed record ListarFacturas(string? Buscar, string? Cursor, int? Limite, bool PorAtender = false);

public sealed class ListarFacturasManejador(IFacturasRepositorio facturas)
    : IManejador<ListarFacturas, Pagina<FacturaDeListaDto>>
{
    public const int LargoMaximoDeBusqueda = 100;

    public async Task<Resultado<Pagina<FacturaDeListaDto>>> ManejarAsync(ListarFacturas consulta, CancellationToken ct)
    {
        var pagina = SolicitudDePagina.Crear(consulta.Cursor, consulta.Limite);
        var errorDeBusqueda = consulta.Buscar?.Length > LargoMaximoDeBusqueda
            ? ErrorDeValidacion.EnCampo("buscar", $"La búsqueda no puede pasar de {LargoMaximoDeBusqueda} caracteres.")
            : null;
        if (ErrorDeValidacion.Unir(pagina.Error, errorDeBusqueda) is { } error)
        {
            return error;
        }

        var leidas = await facturas.ListarAsync(TextoDeBusqueda.Palabras(consulta.Buscar), consulta.PorAtender, pagina.Valor, ct);
        return Pagina.Crear(leidas, pagina.Valor, FacturaDeListaDto.De);
    }
}

public sealed record ObtenerFactura(Guid Id);

public sealed class ObtenerFacturaManejador(IFacturasRepositorio facturas, PresentacionDeFactura presentacion)
    : IManejador<ObtenerFactura, FacturaDto>
{
    public async Task<Resultado<FacturaDto>> ManejarAsync(ObtenerFactura consulta, CancellationToken ct) =>
        await facturas.ObtenerAsync(consulta.Id, ct) is { } factura
            ? await presentacion.DtoAsync(factura, ct)
            : ErroresDeFacturas.NoExiste();
}

/// <summary>Lo que se puede elegir al capturar: quien factura no necesita permiso de configurar sucursales ni series.</summary>
public sealed record ObtenerOpcionesDeFactura;

/// <param name="Predeterminada">La que se propone.</param>
public sealed record SerieParaFacturarDto(Guid Id, string Prefijo, bool Predeterminada);

/// <param name="Series">Sus series de facturas activas; vacía si no tiene.</param>
public sealed record SucursalParaFacturarDto(Guid Id, string Nombre, IReadOnlyList<SerieParaFacturarDto> Series);

public sealed class ObtenerOpcionesDeFacturaManejador(IConsultaSucursales sucursales, IConsultaSeries series)
    : IManejador<ObtenerOpcionesDeFactura, IReadOnlyList<SucursalParaFacturarDto>>
{
    public async Task<Resultado<IReadOnlyList<SucursalParaFacturarDto>>> ManejarAsync(
        ObtenerOpcionesDeFactura consulta, CancellationToken ct)
    {
        var activas = await sucursales.ListarActivasAsync(ct);
        var deFacturas = (await series.ListarActivasAsync(TipoDocumento.Factura, ct)).ToLookup(s => s.SucursalId);
        return Resultado<IReadOnlyList<SucursalParaFacturarDto>>.Exito(
        [
            .. activas.Select(s => new SucursalParaFacturarDto(
                s.Id,
                s.Nombre,
                [.. deFacturas[s.Id].Select(x => new SerieParaFacturarDto(x.Id, x.Prefijo, x.Predeterminada))])),
        ]);
    }
}
