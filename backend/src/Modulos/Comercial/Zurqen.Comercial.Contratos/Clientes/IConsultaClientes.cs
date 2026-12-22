namespace Zurqen.Comercial.Contratos.Clientes;

/// <summary>Los datos del receptor del CFDI. Van todos o ninguno.</summary>
/// <param name="UsoCfdi">El uso de CFDI por defecto; cada factura puede llevar otro.</param>
public sealed record DatosFiscalesDeCliente(
    string Rfc, string NombreFiscal, string RegimenFiscal, string CodigoPostal, string UsoCfdi);

/// <summary>Un cliente de la empresa activa, como lo ven los demás módulos.</summary>
/// <param name="Nombre">Como lo conoce la empresa; el del CFDI es el fiscal.</param>
/// <param name="DatosFiscales">null si no se han capturado: se le puede cotizar, pero no facturar a su nombre.</param>
public sealed record ClienteDeEmpresa(
    Guid Id, string Nombre, DatosFiscalesDeCliente? DatosFiscales, string? Correo, bool Activo);

/// <summary>Clientes de la empresa activa para los demás módulos (RF-COM-01): facturas y cotizaciones.</summary>
public interface IConsultaClientes
{
    /// <summary>
    /// El cliente, activo o dado de baja, o null si no existe en la empresa activa. Los documentos ya emitidos necesitan
    /// ver los dados de baja; quien emite uno nuevo revisa <see cref="ClienteDeEmpresa.Activo"/>, y quien factura, además,
    /// que tenga <see cref="ClienteDeEmpresa.DatosFiscales"/>.
    /// </summary>
    Task<ClienteDeEmpresa?> ObtenerAsync(Guid id, CancellationToken ct);
}
