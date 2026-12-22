using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Comercial.Aplicacion.Clientes;

/// <summary>Datos fiscales de un cliente. Van todos o ninguno.</summary>
/// <param name="UsoCfdi">El uso de CFDI por defecto.</param>
public sealed record DatosFiscalesDeClienteDto(
    string Rfc, string NombreFiscal, string RegimenFiscal, string CodigoPostal, string UsoCfdi)
{
    internal static DatosFiscalesDeClienteDto? De(DatosFiscales? d) =>
        d is null ? null : new(d.Rfc.Valor, d.NombreFiscal, d.RegimenFiscal, d.CodigoPostal, d.UsoCfdi);
}

/// <param name="Nombre">Como lo conoce la empresa; puede ser distinto del fiscal.</param>
/// <param name="DatosFiscales">null si no se han capturado: no se le puede facturar a su nombre.</param>
/// <param name="Telefono">10 dígitos.</param>
public sealed record ClienteDto(
    Guid Id, string Nombre, DatosFiscalesDeClienteDto? DatosFiscales, string? Correo, string? Telefono)
{
    internal static ClienteDto De(Cliente c) =>
        new(c.Id, c.Nombre, DatosFiscalesDeClienteDto.De(c.Fiscales), c.Correo?.Valor, c.Telefono);
}

/// <summary>El cliente en la bitácora (RF-NUC-05).</summary>
public sealed record ClienteEnBitacora(
    string Nombre, DatosFiscalesDeClienteDto? DatosFiscales, string? Correo, string? Telefono, bool Activo)
{
    internal static ClienteEnBitacora De(Cliente c) =>
        new(c.Nombre, DatosFiscalesDeClienteDto.De(c.Fiscales), c.Correo?.Valor, c.Telefono, c.Activo);
}

/// <summary>Los datos fiscales como se capturan: si se mandan, se piden todos. Sus errores van en el campo de cada uno.</summary>
public sealed record DatosFiscalesCapturados(
    string? Rfc, string? NombreFiscal, string? RegimenFiscal, string? CodigoPostal, string? UsoCfdi)
{
    internal Resultado<DatosFiscales> Validar() =>
        DatosFiscales.Crear(Rfc, NombreFiscal, RegimenFiscal, CodigoPostal, UsoCfdi);
}

internal static class ErroresDeClientes
{
    public static ErrorNoEncontrado NoExiste() => new("El cliente no existe.");

    public static ErrorDeConflicto Duplicado(Rfc rfc) => new($"Ya hay un cliente con el RFC {rfc.Valor}.");

    /// <summary>
    /// El error al guardar. Si otra petición ocupó el RFC entre la revisión y el guardado, la base lo rechaza y aquí se
    /// explica (RF-COM-02).
    /// </summary>
    public static Error AlGuardar(Error error, Rfc? rfc) => error is ErrorDeConflicto && rfc is not null ? Duplicado(rfc) : error;
}

internal static class RevisionDeClientes
{
    /// <summary>
    /// Busca las claves de los datos fiscales, vigentes hoy en el centro de México, y las revisa (S2, D2). Sin datos fiscales
    /// no hay nada que revisar.
    /// </summary>
    public static async Task<ErrorDeValidacion?> RevisarAsync(
        this ICatalogosSat catalogos, DatosFiscales? datos, TimeProvider reloj, CancellationToken ct)
    {
        if (datos is null)
        {
            return null;
        }

        var hoy = FechaDeMexico.Hoy(reloj);
        return datos.RevisarEnCatalogos(
            await catalogos.ObtenerVigenteAsync(CatalogoSat.RegimenFiscal, datos.RegimenFiscal, hoy, ct),
            await catalogos.ObtenerVigenteAsync(CatalogoSat.CodigoPostal, datos.CodigoPostal, hoy, ct),
            await catalogos.ObtenerVigenteAsync(CatalogoSat.UsoCfdi, datos.UsoCfdi, hoy, ct));
    }
}
