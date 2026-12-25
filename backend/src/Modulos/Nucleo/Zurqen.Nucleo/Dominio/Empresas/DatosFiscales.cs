using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Nucleo.Dominio.Empresas;

/// <summary>
/// Datos fiscales del emisor (RF-NUC-06), como en su constancia de situación fiscal. <see cref="Crear"/> revisa la forma y
/// el domicilio, y <see cref="RevisarEnCatalogos"/>, que el régimen exista y sea compatible con el RFC.
/// </summary>
public sealed record DatosFiscales
{
    public const int LongitudMaximaDeRazonSocial = 300;

    /// <summary>El objeto en que van los errores del domicilio.</summary>
    public const string CampoDelDomicilio = "domicilio";

    private DatosFiscales(Rfc rfc, string razonSocial, string regimenFiscal, string codigoPostal, Direccion? domicilio)
    {
        Rfc = rfc;
        RazonSocial = razonSocial;
        RegimenFiscal = regimenFiscal;
        CodigoPostal = codigoPostal;
        Domicilio = domicilio;
    }

    public Rfc Rfc { get; }

    public string RazonSocial { get; }

    public string RegimenFiscal { get; }

    public string CodigoPostal { get; }

    /// <summary>El domicilio fiscal completo; solo es null en <see cref="SinDomicilio"/>.</summary>
    public Direccion? Domicilio { get; }

    /// <summary>
    /// El SAT la tiene marcada como no obligada a que le retengan ISR (RF-FIS-03). Solo cuenta en una persona física en RESICO.
    /// </summary>
    public bool SinRetencionDeIsr { get; init; }

    /// <summary>En qué frontera tiene el estímulo que le permite cobrar IVA de 8 % (RF-FIS-05).</summary>
    public EstimuloFronterizo EstimuloFronterizo { get; init; }

    /// <param name="domicilio">Completo. Sus errores van en "domicilio.&lt;campo&gt;".</param>
    /// <param name="codigoPostalEnCatalogo">El del domicilio en <c>c_CodigoPostal</c>, vigente, o null.</param>
    public static Resultado<DatosFiscales> Crear(
        string? rfc,
        string? razonSocial,
        string? regimenFiscal,
        DireccionCapturada? domicilio,
        ClaveSat? codigoPostalEnCatalogo)
    {
        var direccion = Direccion.Crear(
            domicilio ?? new DireccionCapturada(null, null, null, null, null, null), codigoPostalEnCatalogo);
        return Revisar(
                rfc, razonSocial, regimenFiscal, (direccion.Error as ErrorDeValidacion)?.Dentro(CampoDelDomicilio))
            .Mapear(d => new DatosFiscales(
                d.Rfc, d.RazonSocial, d.RegimenFiscal, direccion.Valor.CodigoPostal, direccion.Valor));
    }

    /// <summary>
    /// Solo con el código postal del domicilio, revisado en su forma: para el alta de la empresa inicial, que puede ser antes
    /// de importar los catálogos del SAT.
    /// </summary>
    public static Resultado<DatosFiscales> SinDomicilio(
        string? rfc, string? razonSocial, string? regimenFiscal, string? codigoPostal)
    {
        var cp = codigoPostal?.Trim() ?? string.Empty;
        return Revisar(rfc, razonSocial, regimenFiscal, ReglasDeCodigoPostal.RevisarForma(cp))
            .Mapear(d => new DatosFiscales(d.Rfc, d.RazonSocial, d.RegimenFiscal, cp, null));
    }

    private static Resultado<(Rfc Rfc, string RazonSocial, string RegimenFiscal)> Revisar(
        string? rfc, string? razonSocial, string? regimenFiscal, ErrorDeValidacion? errorDelDomicilio)
    {
        var rfcValido = Rfc.Crear(rfc);
        var razon = razonSocial?.Trim() ?? string.Empty;
        var regimen = regimenFiscal?.Trim() ?? string.Empty;

        var errorDelRfc = rfcValido is { EsExito: true, Valor.EsGenerico: true }
            ? ErrorDeValidacion.EnCampo("rfc", "Los RFC genéricos son para clientes; escribe el RFC de la empresa.")
            : rfcValido.Error;
        var errorDeRazon = razon.Length is 0 or > LongitudMaximaDeRazonSocial
            ? ErrorDeValidacion.EnCampo(
                "razonSocial", "La razón social es obligatoria y admite hasta 300 caracteres.")
            : ReglasDeTextoDelCfdi.Revisar("razonSocial", razon);

        return ErrorDeValidacion.Unir(
            errorDelRfc,
            errorDeRazon,
            ReglasDeRegimenFiscal.RevisarForma(regimen),
            errorDelDomicilio) is { } error
            ? error
            : (rfcValido.Valor, razon, regimen);
    }

    /// <summary>
    /// null si el régimen está vigente en el catálogo del SAT y aplica al tipo de persona del RFC. Recibe lo que encontró en
    /// el catálogo (null: no existe o no está vigente). El código postal ya lo revisó <see cref="Crear"/>.
    /// </summary>
    public ErrorDeValidacion? RevisarEnCatalogos(ClaveSat? regimen) =>
        ReglasDeRegimenFiscal.RevisarEnCatalogo(RegimenFiscal, Rfc, regimen);
}
