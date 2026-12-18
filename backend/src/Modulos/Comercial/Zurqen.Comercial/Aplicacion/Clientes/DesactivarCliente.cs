using Zurqen.Comercial.Dominio.Bitacora;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Comercial.Aplicacion.Clientes;

/// <summary>Baja lógica de un cliente (RF-COM-01): deja de listarse y sus documentos se conservan.</summary>
public sealed record DesactivarCliente(Guid Id);

/// <summary>
/// No hay reactivación: si el cliente regresa, se da de alta otra vez, porque su RFC ya no está ocupado (RF-COM-02).
/// </summary>
public sealed class DesactivarClienteManejador(
    IClientesRepositorio clientes, IBitacora bitacora, IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<DesactivarCliente, SinContenido>
{
    public async Task<Resultado<SinContenido>> ManejarAsync(DesactivarCliente comando, CancellationToken ct)
    {
        if (await clientes.ObtenerActivoParaCambiarAsync(comando.Id, ct) is not { } cliente)
        {
            return ErroresDeClientes.NoExiste();
        }

        var antes = ClienteEnBitacora.De(cliente);
        cliente.Desactivar();
        bitacora.Registrar(
            AccionesComerciales.ClienteDesactivado,
            AccionesComerciales.EntidadCliente,
            cliente.Id,
            antes,
            ClienteEnBitacora.De(cliente));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : SinContenido.Valor;
    }
}
