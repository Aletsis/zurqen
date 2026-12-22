using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Comercial.Aplicacion.Clientes;

/// <summary>Una dirección en México.</summary>
/// <param name="Estado">Sale del código postal.</param>
/// <param name="Municipio">El municipio o la alcaldía.</param>
public sealed record DireccionDto(
    string Calle,
    string NumeroExterior,
    string? NumeroInterior,
    string Colonia,
    string CodigoPostal,
    string Municipio,
    string Estado)
{
    internal static DireccionDto De(Direccion d) =>
        new(d.Calle, d.NumeroExterior, d.NumeroInterior, d.Colonia, d.CodigoPostal, d.Municipio, d.Estado);
}

/// <summary>Datos fiscales de un cliente. Van todos o ninguno.</summary>
/// <param name="CodigoPostal">El de su domicilio fiscal, el que lleva el CFDI.</param>
/// <param name="UsoCfdi">El uso de CFDI por defecto.</param>
/// <param name="Domicilio">
/// null en el público en general y en los clientes dados de alta antes de pedirlo: al editarlos se pide.
/// </param>
public sealed record DatosFiscalesDeClienteDto(
    string Rfc,
    string NombreFiscal,
    string RegimenFiscal,
    string CodigoPostal,
    string UsoCfdi,
    DireccionDto? Domicilio)
{
    internal static DatosFiscalesDeClienteDto? De(DatosFiscales? d) =>
        d is null
            ? null
            : new(
                d.Rfc.Valor,
                d.NombreFiscal,
                d.RegimenFiscal,
                d.CodigoPostal,
                d.UsoCfdi,
                d.Domicilio is { } domicilio ? DireccionDto.De(domicilio) : null);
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

/// <summary>
/// Los datos fiscales como se capturan: si se mandan, se piden todos. Sus errores van en el campo de cada uno, y los del
/// domicilio, en "domicilio.&lt;campo&gt;".
/// </summary>
/// <param name="Domicilio">El fiscal, completo; del público en general basta el código postal.</param>
public sealed record DatosFiscalesCapturados(
    string? Rfc, string? NombreFiscal, string? RegimenFiscal, string? UsoCfdi, DireccionCapturada? Domicilio)
{
    internal Resultado<DatosFiscales> Validar(ClaveSat? codigoPostal) =>
        DatosFiscales.Crear(Rfc, NombreFiscal, RegimenFiscal, UsoCfdi, Domicilio, codigoPostal);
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
    /// El código postal en el catálogo del SAT, vigente hoy en el centro de México (S2, D2), para validar la dirección que
    /// lo lleva; null si no existe, no está vigente o no tiene la forma de un código postal (la dirección dice por qué).
    /// </summary>
    public static async Task<ClaveSat?> BuscarCodigoPostalAsync(
        this ICatalogosSat catalogos, string? codigoPostal, TimeProvider reloj, CancellationToken ct)
    {
        var cp = codigoPostal?.Trim() ?? string.Empty;
        return ReglasDeCodigoPostal.RevisarForma(cp) is null
            ? await catalogos.ObtenerVigenteAsync(CatalogoSat.CodigoPostal, cp, FechaDeMexico.Hoy(reloj), ct)
            : null;
    }

    /// <summary>Los datos de un cliente ya revisados: los fiscales, con su código postal.</summary>
    public static async Task<Resultado<DatosDeCliente>> ValidarAsync(
        this ICatalogosSat catalogos,
        string? nombre,
        DatosFiscalesCapturados? fiscales,
        string? correo,
        string? telefono,
        TimeProvider reloj,
        CancellationToken ct)
    {
        var cp = fiscales is null
            ? null
            : await catalogos.BuscarCodigoPostalAsync(fiscales.Domicilio?.CodigoPostal, reloj, ct);
        return DatosDeCliente.Crear(nombre, fiscales?.Validar(cp), correo, telefono);
    }

    /// <summary>
    /// Busca el régimen y el uso de los datos fiscales, vigentes hoy en el centro de México, y los revisa (S2, D2). Sin
    /// datos fiscales no hay nada que revisar.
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
            await catalogos.ObtenerVigenteAsync(CatalogoSat.UsoCfdi, datos.UsoCfdi, hoy, ct));
    }
}
