namespace Zurqen.Comercial.Contratos.Clientes;

/// <summary>Una dirección en México.</summary>
/// <param name="Municipio">El municipio o la alcaldía.</param>
/// <param name="Estado">El nombre del estado, como lo da el catálogo del SAT para el código postal.</param>
public sealed record DireccionPostal(
    string Calle,
    string NumeroExterior,
    string? NumeroInterior,
    string Colonia,
    string CodigoPostal,
    string Municipio,
    string Estado);

/// <summary>Los datos del receptor del CFDI. Van todos o ninguno.</summary>
/// <param name="CodigoPostal">El de su domicilio fiscal: el único dato del domicilio que lleva el CFDI.</param>
/// <param name="UsoCfdi">El uso de CFDI por defecto; cada factura puede llevar otro.</param>
/// <param name="Domicilio">
/// El domicilio fiscal completo; null en el público en general y en los clientes dados de alta antes de pedirlo.
/// </param>
public sealed record DatosFiscalesDeCliente(
    string Rfc,
    string NombreFiscal,
    string RegimenFiscal,
    string CodigoPostal,
    string UsoCfdi,
    DireccionPostal? Domicilio);

/// <summary>
/// Un lugar de entrega o servicio de un cliente (RF-COM-07). Quien la use en un documento guarda su id y una copia de
/// cómo estaba: si después cambia, el documento no.
/// </summary>
/// <param name="Nombre">Cómo la llama la empresa, por ejemplo "Bodega Apodaca".</param>
/// <param name="Predeterminada">La que se propone al cotizar o pedir.</param>
public sealed record DireccionDeClienteDeEmpresa(
    Guid Id,
    string Nombre,
    DireccionPostal Direccion,
    string? Referencias,
    string? Recibe,
    string? Telefono,
    bool ParaEntrega,
    bool ParaServicio,
    bool Predeterminada);

/// <summary>Un cliente de la empresa activa, como lo ven los demás módulos.</summary>
/// <param name="Nombre">Como lo conoce la empresa; el del CFDI es el fiscal.</param>
/// <param name="DatosFiscales">null si no se han capturado: se le puede cotizar, pero no facturar a su nombre.</param>
public sealed record ClienteDeEmpresa(
    Guid Id, string Nombre, DatosFiscalesDeCliente? DatosFiscales, string? Correo, bool Activo);

/// <summary>
/// Clientes de la empresa activa para los demás módulos (RF-COM-01, RF-COM-07): facturas, cotizaciones y, después, pedidos.
/// </summary>
public interface IConsultaClientes
{
    /// <summary>
    /// El cliente, activo o dado de baja, o null si no existe en la empresa activa. Los documentos ya emitidos necesitan
    /// ver los dados de baja; quien emite uno nuevo revisa <see cref="ClienteDeEmpresa.Activo"/>, y quien factura, además,
    /// que tenga <see cref="ClienteDeEmpresa.DatosFiscales"/>.
    /// </summary>
    Task<ClienteDeEmpresa?> ObtenerAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Las direcciones activas de entrega o servicio del cliente, la predeterminada primero; vacía si no tiene o si el
    /// cliente no existe en la empresa activa.
    /// </summary>
    Task<IReadOnlyList<DireccionDeClienteDeEmpresa>> ListarDireccionesAsync(Guid clienteId, CancellationToken ct);
}
