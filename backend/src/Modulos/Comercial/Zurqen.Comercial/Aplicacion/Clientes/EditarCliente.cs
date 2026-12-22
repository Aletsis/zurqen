using Zurqen.Comercial.Dominio.Bitacora;
using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Comercial.Aplicacion.Clientes;

/// <summary>El cuerpo de <c>PUT /clientes/{id}</c>.</summary>
/// <param name="DatosFiscales">null los quita: ya no se le puede facturar a su nombre y su RFC queda libre.</param>
public sealed record CambiosDeCliente(
    string? Nombre, DatosFiscalesCapturados? DatosFiscales, string? Correo, string? Telefono);

/// <summary>Cambia los datos de un cliente activo (RF-COM-01).</summary>
public sealed record EditarCliente(Guid Id, CambiosDeCliente Datos);

/// <summary>Lo ya emitido no cambia. Si nada cambia, no guarda ni registra.</summary>
public sealed class EditarClienteManejador(
    IClientesRepositorio clientes,
    ICatalogosSat catalogos,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj)
    : IManejador<EditarCliente, ClienteDto>
{
    public async Task<Resultado<ClienteDto>> ManejarAsync(EditarCliente comando, CancellationToken ct)
    {
        var d = comando.Datos;
        var datos = await catalogos.ValidarAsync(d.Nombre, d.DatosFiscales, d.Correo, d.Telefono, reloj, ct);
        if (datos.Error is { } invalidos)
        {
            return invalidos;
        }

        if (await clientes.ObtenerActivoParaCambiarAsync(comando.Id, ct) is not { } cliente)
        {
            return ErroresDeClientes.NoExiste();
        }

        if (await catalogos.RevisarAsync(datos.Valor.Fiscales, reloj, ct) is { } noVigentes)
        {
            return noVigentes;
        }

        var antes = ClienteEnBitacora.De(cliente);
        if (!cliente.Editar(datos.Valor))
        {
            return ClienteDto.De(cliente);
        }

        if (cliente.Rfc is { } rfc && await clientes.ExisteRfcActivoAsync(rfc, cliente.Id, ct))
        {
            return ErroresDeClientes.Duplicado(rfc);
        }

        bitacora.Registrar(
            AccionesComerciales.ClienteEditado,
            AccionesComerciales.EntidadCliente,
            cliente.Id,
            antes,
            ClienteEnBitacora.De(cliente));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? ErroresDeClientes.AlGuardar(error, cliente.Rfc) : ClienteDto.De(cliente);
    }
}
