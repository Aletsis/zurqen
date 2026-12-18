using Zurqen.Comercial.Dominio.Bitacora;
using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Comercial.Aplicacion.Clientes;

/// <summary>Alta de un cliente en la empresa activa (RF-COM-01). El correo y el teléfono son opcionales.</summary>
public sealed record CrearCliente(
    string? Rfc,
    string? NombreFiscal,
    string? RegimenFiscal,
    string? CodigoPostal,
    string? UsoCfdi,
    string? Correo,
    string? Telefono);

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
        var datos = DatosDeCliente.Crear(
            comando.Rfc,
            comando.NombreFiscal,
            comando.RegimenFiscal,
            comando.CodigoPostal,
            comando.UsoCfdi,
            comando.Correo,
            comando.Telefono);
        if (datos.Error is { } invalidos)
        {
            return invalidos;
        }

        if (await catalogos.RevisarAsync(datos.Valor, reloj, ct) is { } noVigentes)
        {
            return noVigentes;
        }

        if (await clientes.ExisteRfcActivoAsync(datos.Valor.Rfc, null, ct))
        {
            return ErroresDeClientes.Duplicado(datos.Valor.Rfc);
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

        // Si otra petición dio de alta el mismo RFC entre la revisión y el guardado, la base lo rechaza (RF-COM-02).
        return guardado.Error switch
        {
            null => ClienteDto.De(nuevo),
            ErrorDeConflicto => ErroresDeClientes.Duplicado(nuevo.Rfc),
            var otro => otro,
        };
    }
}
