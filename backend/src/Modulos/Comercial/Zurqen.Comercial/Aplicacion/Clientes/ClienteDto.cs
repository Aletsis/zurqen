using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Comercial.Aplicacion.Clientes;

/// <param name="UsoCfdi">El uso de CFDI por defecto.</param>
/// <param name="Telefono">10 dígitos.</param>
public sealed record ClienteDto(
    Guid Id,
    string Rfc,
    string NombreFiscal,
    string RegimenFiscal,
    string CodigoPostal,
    string UsoCfdi,
    string? Correo,
    string? Telefono)
{
    internal static ClienteDto De(Cliente c) => new(
        c.Id, c.Rfc.Valor, c.NombreFiscal, c.RegimenFiscal, c.CodigoPostal, c.UsoCfdi, c.Correo?.Valor, c.Telefono);
}

/// <summary>El cliente en la bitácora (RF-NUC-05).</summary>
public sealed record ClienteEnBitacora(
    string Rfc,
    string NombreFiscal,
    string RegimenFiscal,
    string CodigoPostal,
    string UsoCfdi,
    string? Correo,
    string? Telefono,
    bool Activo)
{
    internal static ClienteEnBitacora De(Cliente c) => new(
        c.Rfc.Valor, c.NombreFiscal, c.RegimenFiscal, c.CodigoPostal, c.UsoCfdi, c.Correo?.Valor, c.Telefono, c.Activo);
}

internal static class ErroresDeClientes
{
    public static ErrorNoEncontrado NoExiste() => new("El cliente no existe.");

    public static ErrorDeConflicto Duplicado(Rfc rfc) => new($"Ya hay un cliente con el RFC {rfc.Valor}.");
}

internal static class RevisionDeClientes
{
    /// <summary>Busca las claves del cliente, vigentes hoy en el centro de México, y las revisa (S2, D2).</summary>
    public static async Task<ErrorDeValidacion?> RevisarAsync(
        this ICatalogosSat catalogos, DatosDeCliente datos, TimeProvider reloj, CancellationToken ct)
    {
        var hoy = FechaDeMexico.Hoy(reloj);
        return datos.RevisarEnCatalogos(
            await catalogos.ObtenerVigenteAsync(CatalogoSat.RegimenFiscal, datos.RegimenFiscal, hoy, ct),
            await catalogos.ObtenerVigenteAsync(CatalogoSat.CodigoPostal, datos.CodigoPostal, hoy, ct),
            await catalogos.ObtenerVigenteAsync(CatalogoSat.UsoCfdi, datos.UsoCfdi, hoy, ct));
    }
}
