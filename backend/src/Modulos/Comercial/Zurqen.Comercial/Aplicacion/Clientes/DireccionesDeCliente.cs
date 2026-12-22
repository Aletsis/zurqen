using Zurqen.Comercial.Dominio.Bitacora;
using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Comercial.Aplicacion.Clientes;

/// <summary>Un lugar de entrega o servicio de un cliente (RF-COM-07).</summary>
/// <param name="Nombre">Cómo la llama la empresa, por ejemplo "Bodega Apodaca".</param>
/// <param name="Predeterminada">La que se propone al cotizar o pedir.</param>
public sealed record DireccionDeClienteDto(
    Guid Id,
    string Nombre,
    DireccionDto Direccion,
    string? Referencias,
    string? Recibe,
    string? Telefono,
    bool ParaEntrega,
    bool ParaServicio,
    bool Predeterminada)
{
    internal static DireccionDeClienteDto De(Cliente cliente, DireccionDeCliente d) =>
        new(
            d.Id,
            d.Nombre,
            DireccionDto.De(d.Direccion),
            d.Referencias,
            d.Recibe,
            d.Telefono,
            d.ParaEntrega,
            d.ParaServicio,
            d.Id == cliente.DireccionPredeterminadaId);
}

/// <summary>La dirección en la bitácora (RF-NUC-05).</summary>
public sealed record DireccionDeClienteEnBitacora(
    Guid ClienteId,
    string Nombre,
    DireccionDto Direccion,
    string? Referencias,
    string? Recibe,
    string? Telefono,
    bool ParaEntrega,
    bool ParaServicio,
    bool Predeterminada,
    bool Activa)
{
    internal static DireccionDeClienteEnBitacora De(Cliente cliente, DireccionDeCliente d) =>
        new(
            cliente.Id,
            d.Nombre,
            DireccionDto.De(d.Direccion),
            d.Referencias,
            d.Recibe,
            d.Telefono,
            d.ParaEntrega,
            d.ParaServicio,
            d.Id == cliente.DireccionPredeterminadaId,
            d.Activa);
}

/// <summary>
/// El cuerpo para agregar o editar una dirección. Los errores de <see cref="Direccion"/> van en "direccion.&lt;campo&gt;".
/// </summary>
/// <param name="ParaEntrega">Al menos uno de los dos usos.</param>
public sealed record DireccionDeClienteCapturada(
    string? Nombre,
    DireccionCapturada? Direccion,
    string? Referencias,
    string? Recibe,
    string? Telefono,
    bool ParaEntrega,
    bool ParaServicio)
{
    internal async Task<Resultado<DatosDeDireccionDeCliente>> ValidarAsync(
        ICatalogosSat catalogos, TimeProvider reloj, CancellationToken ct)
    {
        var capturada = Direccion ?? new DireccionCapturada(null, null, null, null, null, null);
        var cp = await catalogos.BuscarCodigoPostalAsync(capturada.CodigoPostal, reloj, ct);
        return DatosDeDireccionDeCliente.Crear(
            Nombre,
            Compartido.Dominio.Direccion.Crear(capturada, cp),
            Referencias,
            Recibe,
            Telefono,
            ParaEntrega,
            ParaServicio);
    }
}

internal static class ErroresDeDirecciones
{
    public static ErrorNoEncontrado NoExiste() => new("La dirección no existe.");
}

/// <summary>Las direcciones activas de un cliente, activo o dado de baja; la predeterminada primero.</summary>
public sealed record ListarDireccionesDeCliente(Guid ClienteId);

public sealed class ListarDireccionesDeClienteManejador(IClientesRepositorio clientes)
    : IManejador<ListarDireccionesDeCliente, IReadOnlyList<DireccionDeClienteDto>>
{
    public async Task<Resultado<IReadOnlyList<DireccionDeClienteDto>>> ManejarAsync(
        ListarDireccionesDeCliente consulta, CancellationToken ct) =>
        await clientes.ObtenerAsync(consulta.ClienteId, ct) is { } cliente
            ? cliente.DireccionesActivas.Select(d => DireccionDeClienteDto.De(cliente, d)).ToList()
            : ErroresDeClientes.NoExiste();
}

/// <summary>Agrega una dirección a un cliente activo; si es la primera, queda como predeterminada.</summary>
public sealed record AgregarDireccionDeCliente(Guid ClienteId, DireccionDeClienteCapturada Datos);

public sealed class AgregarDireccionDeClienteManejador(
    IClientesRepositorio clientes,
    ICatalogosSat catalogos,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj)
    : IManejador<AgregarDireccionDeCliente, DireccionDeClienteDto>
{
    public async Task<Resultado<DireccionDeClienteDto>> ManejarAsync(
        AgregarDireccionDeCliente comando, CancellationToken ct)
    {
        var datos = await comando.Datos.ValidarAsync(catalogos, reloj, ct);
        if (datos.Error is { } invalidos)
        {
            return invalidos;
        }

        if (await clientes.ObtenerActivoParaCambiarAsync(comando.ClienteId, ct) is not { } cliente)
        {
            return ErroresDeClientes.NoExiste();
        }

        var nueva = cliente.AgregarDireccion(datos.Valor);
        clientes.AgregarDireccion(nueva);
        bitacora.Registrar(
            AccionesComerciales.DireccionDeClienteCreada,
            AccionesComerciales.EntidadDireccionDeCliente,
            nueva.Id,
            null,
            DireccionDeClienteEnBitacora.De(cliente, nueva));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : DireccionDeClienteDto.De(cliente, nueva);
    }
}

/// <summary>Cambia una dirección activa de un cliente activo. Lo ya emitido conserva su copia.</summary>
public sealed record EditarDireccionDeCliente(Guid ClienteId, Guid DireccionId, DireccionDeClienteCapturada Datos);

/// <summary>Si nada cambia, no guarda ni registra.</summary>
public sealed class EditarDireccionDeClienteManejador(
    IClientesRepositorio clientes,
    ICatalogosSat catalogos,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj)
    : IManejador<EditarDireccionDeCliente, DireccionDeClienteDto>
{
    public async Task<Resultado<DireccionDeClienteDto>> ManejarAsync(
        EditarDireccionDeCliente comando, CancellationToken ct)
    {
        var datos = await comando.Datos.ValidarAsync(catalogos, reloj, ct);
        if (datos.Error is { } invalidos)
        {
            return invalidos;
        }

        if (await clientes.ObtenerActivoParaCambiarAsync(comando.ClienteId, ct) is not { } cliente)
        {
            return ErroresDeClientes.NoExiste();
        }

        if (cliente.DireccionActiva(comando.DireccionId) is not { } direccion)
        {
            return ErroresDeDirecciones.NoExiste();
        }

        var antes = DireccionDeClienteEnBitacora.De(cliente, direccion);
        if (!direccion.Editar(datos.Valor))
        {
            return DireccionDeClienteDto.De(cliente, direccion);
        }

        bitacora.Registrar(
            AccionesComerciales.DireccionDeClienteEditada,
            AccionesComerciales.EntidadDireccionDeCliente,
            direccion.Id,
            antes,
            DireccionDeClienteEnBitacora.De(cliente, direccion));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : DireccionDeClienteDto.De(cliente, direccion);
    }
}

/// <summary>La que se propondrá al cotizar o pedir.</summary>
public sealed record PredeterminarDireccionDeCliente(Guid ClienteId, Guid DireccionId);

/// <summary>Si ya lo era, no guarda ni registra.</summary>
public sealed class PredeterminarDireccionDeClienteManejador(
    IClientesRepositorio clientes, IBitacora bitacora, IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<PredeterminarDireccionDeCliente, SinContenido>
{
    public async Task<Resultado<SinContenido>> ManejarAsync(
        PredeterminarDireccionDeCliente comando, CancellationToken ct)
    {
        if (await clientes.ObtenerActivoParaCambiarAsync(comando.ClienteId, ct) is not { } cliente)
        {
            return ErroresDeClientes.NoExiste();
        }

        if (cliente.DireccionActiva(comando.DireccionId) is not { } direccion)
        {
            return ErroresDeDirecciones.NoExiste();
        }

        var antes = DireccionDeClienteEnBitacora.De(cliente, direccion);
        if (!cliente.Predeterminar(direccion))
        {
            return SinContenido.Valor;
        }

        bitacora.Registrar(
            AccionesComerciales.DireccionDeClientePredeterminada,
            AccionesComerciales.EntidadDireccionDeCliente,
            direccion.Id,
            antes,
            DireccionDeClienteEnBitacora.De(cliente, direccion));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : SinContenido.Valor;
    }
}

/// <summary>
/// Baja lógica: deja de proponerse y los documentos que la usaron la conservan. Si era la predeterminada, pasa a serlo la
/// activa más antigua.
/// </summary>
public sealed record DesactivarDireccionDeCliente(Guid ClienteId, Guid DireccionId);

public sealed class DesactivarDireccionDeClienteManejador(
    IClientesRepositorio clientes, IBitacora bitacora, IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<DesactivarDireccionDeCliente, SinContenido>
{
    public async Task<Resultado<SinContenido>> ManejarAsync(DesactivarDireccionDeCliente comando, CancellationToken ct)
    {
        if (await clientes.ObtenerActivoParaCambiarAsync(comando.ClienteId, ct) is not { } cliente)
        {
            return ErroresDeClientes.NoExiste();
        }

        if (cliente.DireccionActiva(comando.DireccionId) is not { } direccion)
        {
            return ErroresDeDirecciones.NoExiste();
        }

        var antes = DireccionDeClienteEnBitacora.De(cliente, direccion);
        var siguiente = cliente.DesactivarDireccion(direccion);
        var antesDeLaSiguiente = siguiente is null ? null : DireccionDeClienteEnBitacora.De(cliente, siguiente) with
        {
            Predeterminada = false,
        };
        bitacora.Registrar(
            AccionesComerciales.DireccionDeClienteDesactivada,
            AccionesComerciales.EntidadDireccionDeCliente,
            direccion.Id,
            antes,
            DireccionDeClienteEnBitacora.De(cliente, direccion));
        if (siguiente is not null)
        {
            bitacora.Registrar(
                AccionesComerciales.DireccionDeClientePredeterminada,
                AccionesComerciales.EntidadDireccionDeCliente,
                siguiente.Id,
                antesDeLaSiguiente,
                DireccionDeClienteEnBitacora.De(cliente, siguiente));
        }

        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : SinContenido.Valor;
    }
}
