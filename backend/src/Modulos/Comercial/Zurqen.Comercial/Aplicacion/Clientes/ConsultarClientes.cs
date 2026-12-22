using Zurqen.Comercial.Contratos.Clientes;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Aplicacion.Clientes;

/// <summary>Clientes activos de la empresa activa, en orden de alta (RF-COM-01).</summary>
/// <param name="Buscar">Palabras que deben aparecer en el nombre, el RFC o el nombre fiscal, sin importar acentos.</param>
public sealed record ListarClientes(string? Buscar, string? Cursor, int? Limite);

public sealed class ListarClientesManejador(IClientesRepositorio clientes)
    : IManejador<ListarClientes, Pagina<ClienteDto>>
{
    public const int LargoMaximoDeBusqueda = 100;

    public async Task<Resultado<Pagina<ClienteDto>>> ManejarAsync(ListarClientes consulta, CancellationToken ct)
    {
        var pagina = SolicitudDePagina.Crear(consulta.Cursor, consulta.Limite);
        var errorDeBusqueda = consulta.Buscar?.Length > LargoMaximoDeBusqueda
            ? ErrorDeValidacion.EnCampo("buscar", $"La búsqueda no puede pasar de {LargoMaximoDeBusqueda} caracteres.")
            : null;
        if (ErrorDeValidacion.Unir(pagina.Error, errorDeBusqueda) is { } error)
        {
            return error;
        }

        var leidos = await clientes.ListarActivosAsync(TextoDeBusqueda.Palabras(consulta.Buscar), pagina.Valor, ct);
        return Pagina.Crear(leidos, pagina.Valor, ClienteDto.De);
    }
}

/// <summary>Lo que los demás módulos consultan de los clientes.</summary>
public sealed class ConsultaClientes(IClientesRepositorio clientes) : IConsultaClientes
{
    public async Task<ClienteDeEmpresa?> ObtenerAsync(Guid id, CancellationToken ct) =>
        await clientes.ObtenerAsync(id, ct) is { } c
            ? new ClienteDeEmpresa(
                c.Id,
                c.Nombre,
                c.Fiscales is { } f
                    ? new DatosFiscalesDeCliente(
                        f.Rfc.Valor,
                        f.NombreFiscal,
                        f.RegimenFiscal,
                        f.CodigoPostal,
                        f.UsoCfdi,
                        f.Domicilio is { } d ? Postal(d) : null)
                    : null,
                c.Correo?.Valor,
                c.Activo)
            : null;

    public async Task<IReadOnlyList<DireccionDeClienteDeEmpresa>> ListarDireccionesAsync(
        Guid clienteId, CancellationToken ct) =>
        await clientes.ObtenerAsync(clienteId, ct) is { } c
            ? c.DireccionesActivas.Select(d => new DireccionDeClienteDeEmpresa(
                    d.Id,
                    d.Nombre,
                    Postal(d.Direccion),
                    d.Referencias,
                    d.Recibe,
                    d.Telefono,
                    d.ParaEntrega,
                    d.ParaServicio,
                    d.Id == c.DireccionPredeterminadaId))
                .ToList()
            : [];

    private static DireccionPostal Postal(Direccion d) =>
        new(d.Calle, d.NumeroExterior, d.NumeroInterior, d.Colonia, d.CodigoPostal, d.Municipio, d.Estado);
}
