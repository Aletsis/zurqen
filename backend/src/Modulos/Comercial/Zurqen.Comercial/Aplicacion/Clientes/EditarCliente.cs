using Zurqen.Comercial.Dominio.Bitacora;
using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Comercial.Aplicacion.Clientes;

/// <summary>El cuerpo de <c>PUT /clientes/{id}</c>.</summary>
public sealed record CambiosDeCliente(
    string? Rfc,
    string? NombreFiscal,
    string? RegimenFiscal,
    string? CodigoPostal,
    string? UsoCfdi,
    string? Correo,
    string? Telefono);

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
        var datos = DatosDeCliente.Crear(
            d.Rfc, d.NombreFiscal, d.RegimenFiscal, d.CodigoPostal, d.UsoCfdi, d.Correo, d.Telefono);
        if (datos.Error is { } invalidos)
        {
            return invalidos;
        }

        if (await clientes.ObtenerActivoParaCambiarAsync(comando.Id, ct) is not { } cliente)
        {
            return ErroresDeClientes.NoExiste();
        }

        if (await catalogos.RevisarAsync(datos.Valor, reloj, ct) is { } noVigentes)
        {
            return noVigentes;
        }

        var antes = ClienteEnBitacora.De(cliente);
        if (!cliente.Editar(datos.Valor))
        {
            return ClienteDto.De(cliente);
        }

        if (await clientes.ExisteRfcActivoAsync(cliente.Rfc, cliente.Id, ct))
        {
            return ErroresDeClientes.Duplicado(cliente.Rfc);
        }

        bitacora.Registrar(
            AccionesComerciales.ClienteEditado,
            AccionesComerciales.EntidadCliente,
            cliente.Id,
            antes,
            ClienteEnBitacora.De(cliente));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error switch
        {
            null => ClienteDto.De(cliente),
            ErrorDeConflicto => ErroresDeClientes.Duplicado(cliente.Rfc),
            var otro => otro,
        };
    }
}
