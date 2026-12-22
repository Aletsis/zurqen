using Zurqen.Comercial.Dominio.Bitacora;
using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Comercial.Aplicacion.Clientes;

/// <summary>Alta de un cliente en la empresa activa (RF-COM-01). Solo el nombre es obligatorio.</summary>
/// <param name="DatosFiscales">null para quien todavía no se le factura.</param>
public sealed record CrearCliente(
    string? Nombre, DatosFiscalesCapturados? DatosFiscales, string? Correo, string? Telefono);

public sealed class CrearClienteManejador(
    IClientesRepositorio clientes,
    ICatalogosSat catalogos,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj)
    : IManejador<CrearCliente, ClienteDto>
{
    public async Task<Resultado<ClienteDto>> ManejarAsync(CrearCliente comando, CancellationToken ct)
    {
        var datos = await catalogos.ValidarAsync(
            comando.Nombre, comando.DatosFiscales, comando.Correo, comando.Telefono, reloj, ct);
        if (datos.Error is { } invalidos)
        {
            return invalidos;
        }

        if (await catalogos.RevisarAsync(datos.Valor.Fiscales, reloj, ct) is { } noVigentes)
        {
            return noVigentes;
        }

        if (datos.Valor.Fiscales?.Rfc is { } rfc && await clientes.ExisteRfcActivoAsync(rfc, null, ct))
        {
            return ErroresDeClientes.Duplicado(rfc);
        }

        var nuevo = Cliente.Crear(datos.Valor);
        clientes.Agregar(nuevo);
        bitacora.Registrar(
            AccionesComerciales.ClienteCreado,
            AccionesComerciales.EntidadCliente,
            nuevo.Id,
            null,
            ClienteEnBitacora.De(nuevo));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? ErroresDeClientes.AlGuardar(error, nuevo.Rfc) : ClienteDto.De(nuevo);
    }
}
