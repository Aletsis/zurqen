namespace Zurqen.Comercial.Contratos.Clientes;

/// <summary>Un cliente de la empresa activa, como lo ven los demás módulos: los datos del receptor del CFDI.</summary>
/// <param name="UsoCfdi">El uso de CFDI por defecto; cada factura puede llevar otro.</param>
public sealed record ClienteDeEmpresa(
    Guid Id,
    string Rfc,
    string NombreFiscal,
    string RegimenFiscal,
    string CodigoPostal,
    string UsoCfdi,
    string? Correo,
    bool Activo);

/// <summary>Clientes de la empresa activa para los demás módulos (RF-COM-01): facturas y cotizaciones.</summary>
public interface IConsultaClientes
{
    /// <summary>
    /// El cliente, activo o dado de baja, o null si no existe en la empresa activa. Los documentos ya emitidos necesitan
    /// ver los dados de baja; quien emite uno nuevo revisa <see cref="ClienteDeEmpresa.Activo"/>.
    /// </summary>
    Task<ClienteDeEmpresa?> ObtenerAsync(Guid id, CancellationToken ct);
}
