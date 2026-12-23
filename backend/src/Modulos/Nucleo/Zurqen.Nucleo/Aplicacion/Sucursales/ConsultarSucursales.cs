using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Sucursales;
using Zurqen.Nucleo.Dominio.Sucursales;

namespace Zurqen.Nucleo.Aplicacion.Sucursales;

/// <summary>Sucursales de la empresa activa, activas o no, en orden de alta (RF-NUC-14).</summary>
public sealed record ListarSucursales(string? Cursor, int? Limite);

public sealed class ListarSucursalesManejador(ISucursalesRepositorio sucursales)
    : IManejador<ListarSucursales, Pagina<SucursalDto>>
{
    public async Task<Resultado<Pagina<SucursalDto>>> ManejarAsync(ListarSucursales consulta, CancellationToken ct)
    {
        var solicitud = SolicitudDePagina.Crear(consulta.Cursor, consulta.Limite);
        if (solicitud.Error is { } error)
        {
            return error;
        }

        var leidas = await sucursales.ListarAsync(solicitud.Valor, ct);
        return Pagina.Crear(leidas, solicitud.Valor, SucursalDto.De);
    }
}

/// <summary>Lo que los demás módulos consultan de las sucursales.</summary>
public sealed class ConsultaSucursales(ISucursalesRepositorio sucursales) : IConsultaSucursales
{
    public async Task<SucursalDeEmpresa?> ObtenerAsync(Guid id, CancellationToken ct) =>
        await sucursales.ObtenerAsync(id, ct) is { } s ? De(s) : null;

    public async Task<IReadOnlyList<SucursalDeEmpresa>> ListarActivasAsync(CancellationToken ct) =>
        [.. (await sucursales.ListarActivasAsync(ct)).Select(De)];

    private static SucursalDeEmpresa De(Sucursal s) => new(s.Id, s.Clave, s.Nombre, s.CodigoPostal, s.Activa);
}
