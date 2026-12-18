using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Comercial.Dominio.Clientes;

/// <summary>
/// Lo que se captura de un cliente (RF-COM-01), como en su constancia de situación fiscal. <see cref="Crear"/> revisa la
/// forma y <see cref="RevisarEnCatalogos"/>, que las claves existan y apliquen al tipo de persona del RFC.
/// </summary>
public sealed record DatosDeCliente
{
    public const int LongitudMaximaDeNombre = 300;
    public const int DigitosDelTelefono = 10;

    /// <summary>Con el RFC genérico del público en general, el SAT solo acepta este régimen y este uso.</summary>
    public const string RegimenDelPublicoEnGeneral = "616";

    /// <inheritdoc cref="RegimenDelPublicoEnGeneral"/>
    public const string UsoDelPublicoEnGeneral = "S01";

    private DatosDeCliente(
        Rfc rfc,
        string nombreFiscal,
        string regimenFiscal,
        string codigoPostal,
        string usoCfdi,
        CorreoElectronico? correo,
        string? telefono)
    {
        Rfc = rfc;
        NombreFiscal = nombreFiscal;
        RegimenFiscal = regimenFiscal;
        CodigoPostal = codigoPostal;
        UsoCfdi = usoCfdi;
        Correo = correo;
        Telefono = telefono;
    }

    public Rfc Rfc { get; }

    public string NombreFiscal { get; }

    public string RegimenFiscal { get; }

    public string CodigoPostal { get; }

    public string UsoCfdi { get; }

    public CorreoElectronico? Correo { get; }

    /// <summary>Solo los 10 dígitos.</summary>
    public string? Telefono { get; }

    public static Resultado<DatosDeCliente> Crear(
        string? rfc,
        string? nombreFiscal,
        string? regimenFiscal,
        string? codigoPostal,
        string? usoCfdi,
        string? correo,
        string? telefono)
    {
        var rfcValido = Rfc.Crear(rfc);
        var nombre = nombreFiscal?.Trim() ?? string.Empty;
        var regimen = regimenFiscal?.Trim() ?? string.Empty;
        var cp = codigoPostal?.Trim() ?? string.Empty;
        var uso = usoCfdi?.Trim().ToUpperInvariant() ?? string.Empty;
        var correoValido = string.IsNullOrWhiteSpace(correo) ? null : CorreoElectronico.Crear(correo);
        var digitos = DigitosDe(telefono);

        var errorDelRfc = rfcValido is { EsExito: true, Valor.Valor: Rfc.Extranjero }
            ? ErrorDeValidacion.EnCampo(
                "rfc", $"El RFC {Rfc.Extranjero} es de clientes extranjeros, que todavía no se pueden facturar aquí.")
            : rfcValido.Error;
        var errorDelNombre = nombre.Length is 0 or > LongitudMaximaDeNombre
            ? ErrorDeValidacion.EnCampo(
                "nombreFiscal", "El nombre fiscal es obligatorio y admite hasta 300 caracteres.")
            : null;
        var errorDelUso = uso.Length is < 3 or > 4 || !uso.All(char.IsAsciiLetterOrDigit)
            ? ErrorDeValidacion.EnCampo(
                "usoCfdi", "El uso de CFDI es la clave del catálogo del SAT, por ejemplo G03.")
            : null;
        var errorDelTelefono = digitos is not null && (digitos.Length != DigitosDelTelefono || !digitos.All(char.IsAsciiDigit))
            ? ErrorDeValidacion.EnCampo("telefono", "El teléfono debe tener 10 dígitos.")
            : null;

        return ErrorDeValidacion.Unir(
            errorDelRfc,
            errorDelNombre,
            ReglasDeRegimenFiscal.RevisarForma(regimen),
            ReglasDeCodigoPostal.RevisarForma(cp),
            errorDelUso,
            correoValido?.Error,
            errorDelTelefono) is { } error
            ? error
            : new DatosDeCliente(rfcValido.Valor, nombre, regimen, cp, uso, correoValido?.Valor, digitos);
    }

    /// <summary>
    /// null si el régimen, el código postal y el uso están vigentes en los catálogos del SAT y el régimen y el uso aplican
    /// al tipo de persona del RFC. Recibe lo que encontró en cada catálogo (null: no existe o no está vigente). Que el uso
    /// admita el régimen del cliente es RF-FIS-04, de Fiscal.
    /// </summary>
    public ErrorDeValidacion? RevisarEnCatalogos(ClaveSat? regimen, ClaveSat? codigoPostal, ClaveSat? uso)
    {
        var cp = ReglasDeCodigoPostal.RevisarVigencia(CodigoPostal, codigoPostal);
        return Rfc.Valor == Rfc.PublicoEnGeneral
            ? ErrorDeValidacion.Unir(
                RegimenFiscal == RegimenDelPublicoEnGeneral
                    ? null
                    : ErrorDeValidacion.EnCampo(
                        "regimenFiscal", $"El público en general lleva el régimen {RegimenDelPublicoEnGeneral}."),
                cp,
                UsoCfdi == UsoDelPublicoEnGeneral
                    ? null
                    : ErrorDeValidacion.EnCampo(
                        "usoCfdi", $"El público en general lleva el uso de CFDI {UsoDelPublicoEnGeneral}."))
            : ErrorDeValidacion.Unir(
                ReglasDeRegimenFiscal.RevisarEnCatalogo(RegimenFiscal, Rfc, regimen), cp, RevisarUso(uso));
    }

    private ErrorDeValidacion? RevisarUso(ClaveSat? uso) =>
        uso switch
        {
            null => ErrorDeValidacion.EnCampo(
                "usoCfdi", $"El uso de CFDI {UsoCfdi} no está vigente en el catálogo del SAT."),
            _ when !uso.AplicaA(Rfc) => ErrorDeValidacion.EnCampo(
                "usoCfdi",
                $"El uso {uso.Clave} ({uso.Descripcion}) no aplica a una persona "
                + $"{(Rfc.EsPersonaMoral ? "moral" : "física")}, que es lo que indica el RFC."),
            _ => null,
        };

    /// <summary>
    /// El teléfono sin los espacios, guiones, puntos y paréntesis con que se suele escribir, ni la lada de México; null si
    /// no se capturó.
    /// </summary>
    private static string? DigitosDe(string? telefono)
    {
        var limpio = string.Concat((telefono ?? string.Empty).Where(c => !char.IsWhiteSpace(c) && !"-.()".Contains(c)));
        return limpio.Length == 0 ? null : limpio.StartsWith("+52", StringComparison.Ordinal) ? limpio[3..] : limpio;
    }
}
