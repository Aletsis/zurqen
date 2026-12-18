using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Nucleo.Dominio.Empresas;

/// <summary>
/// Datos fiscales del emisor (RF-NUC-06), como en su constancia de situación fiscal. <see cref="Crear"/> revisa la
/// forma y <see cref="RevisarEnCatalogos"/>, que las claves existan y sean compatibles con el RFC.
/// </summary>
public sealed record DatosFiscales
{
    public const int LongitudMaximaDeRazonSocial = 300;

    private DatosFiscales(Rfc rfc, string razonSocial, string regimenFiscal, string codigoPostal)
    {
        Rfc = rfc;
        RazonSocial = razonSocial;
        RegimenFiscal = regimenFiscal;
        CodigoPostal = codigoPostal;
    }

    public Rfc Rfc { get; }

    public string RazonSocial { get; }

    public string RegimenFiscal { get; }

    public string CodigoPostal { get; }

    public static Resultado<DatosFiscales> Crear(
        string? rfc, string? razonSocial, string? regimenFiscal, string? codigoPostal)
    {
        var rfcValido = Rfc.Crear(rfc);
        var razon = razonSocial?.Trim() ?? string.Empty;
        var regimen = regimenFiscal?.Trim() ?? string.Empty;
        var cp = codigoPostal?.Trim() ?? string.Empty;

        var errorDelRfc = rfcValido is { EsExito: true, Valor.EsGenerico: true }
            ? ErrorDeValidacion.EnCampo("rfc", "Los RFC genéricos son para clientes; escribe el RFC de la empresa.")
            : rfcValido.Error;
        var errorDeRazon = razon.Length is 0 or > LongitudMaximaDeRazonSocial
            ? ErrorDeValidacion.EnCampo(
                "razonSocial", "La razón social es obligatoria y admite hasta 300 caracteres.")
            : null;
        var errorDeRegimen = regimen.Length != 3 || !regimen.All(char.IsAsciiDigit)
            ? ErrorDeValidacion.EnCampo(
                "regimenFiscal", "El régimen fiscal es la clave de 3 dígitos del catálogo del SAT, por ejemplo 601.")
            : null;
        var errorDeCp = cp.Length != 5 || !cp.All(char.IsAsciiDigit)
            ? ErrorDeValidacion.EnCampo("codigoPostal", "El código postal debe tener 5 dígitos.")
            : null;

        return ErrorDeValidacion.Unir(errorDelRfc, errorDeRazon, errorDeRegimen, errorDeCp) is { } error
            ? error
            : new DatosFiscales(rfcValido.Valor, razon, regimen, cp);
    }

    /// <summary>
    /// null si el régimen y el código postal están vigentes en los catálogos del SAT y el régimen aplica al tipo de
    /// persona del RFC. Recibe lo que encontró en cada catálogo (null: no existe o no está vigente).
    /// </summary>
    public ErrorDeValidacion? RevisarEnCatalogos(ClaveSat? regimen, ClaveSat? codigoPostal)
    {
        var errorDeRegimen = regimen switch
        {
            null => ErrorDeValidacion.EnCampo(
                "regimenFiscal", $"El régimen fiscal {RegimenFiscal} no está vigente en el catálogo del SAT."),
            _ when !Aplica(regimen) => ErrorDeValidacion.EnCampo(
                "regimenFiscal",
                $"El régimen {regimen.Clave} ({regimen.Descripcion}) no aplica a una persona "
                + $"{(Rfc.EsPersonaMoral ? "moral" : "física")}, que es lo que indica el RFC."),
            _ => null,
        };
        var errorDeCp = codigoPostal is null
            ? ErrorDeValidacion.EnCampo(
                "codigoPostal", $"El código postal {CodigoPostal} no está vigente en el catálogo del SAT.")
            : null;

        return ErrorDeValidacion.Unir(errorDeRegimen, errorDeCp);
    }

    private bool Aplica(ClaveSat regimen) =>
        regimen.Atributos.GetValueOrDefault(Rfc.EsPersonaMoral ? "moral" : "fisica") == "true";
}
