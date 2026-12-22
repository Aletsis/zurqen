using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Comercial.Dominio.Clientes;

/// <summary>
/// Lo que hace falta para facturarle a un cliente (RF-COM-01), como en su constancia de situación fiscal. Van todos o
/// ninguno. <see cref="Crear"/> revisa la forma y el domicilio fiscal, y <see cref="RevisarEnCatalogos"/>, que el régimen
/// y el uso existan y apliquen al tipo de persona del RFC.
/// </summary>
public sealed record DatosFiscales
{
    public const int LongitudMaximaDeNombre = 300;

    /// <summary>El objeto en que van los errores del domicilio.</summary>
    public const string CampoDelDomicilio = "domicilio";

    /// <summary>Con el RFC genérico del público en general, el SAT solo acepta este régimen y este uso.</summary>
    public const string RegimenDelPublicoEnGeneral = "616";

    /// <inheritdoc cref="RegimenDelPublicoEnGeneral"/>
    public const string UsoDelPublicoEnGeneral = "S01";

    /// <summary>Solo para CFDI de nómina: nunca es el uso de una factura a un cliente.</summary>
    public const string UsoDeNomina = "CN01";

    /// <summary>Solo para recibos de pago: lo pone ZURQEN al emitirlos, no el cliente.</summary>
    public const string UsoDePagos = "CP01";

    private DatosFiscales(
        Rfc rfc, string nombreFiscal, string regimenFiscal, string codigoPostal, string usoCfdi, Direccion? domicilio)
    {
        Rfc = rfc;
        NombreFiscal = nombreFiscal;
        RegimenFiscal = regimenFiscal;
        CodigoPostal = codigoPostal;
        UsoCfdi = usoCfdi;
        Domicilio = domicilio;
    }

    /// <summary>Dice si es persona moral o física.</summary>
    public Rfc Rfc { get; }

    /// <summary>Exactamente como en la constancia: el CFDI 4.0 lo compara con el del SAT.</summary>
    public string NombreFiscal { get; }

    public string RegimenFiscal { get; }

    /// <summary>El de su domicilio fiscal: el único dato del domicilio que lleva el CFDI.</summary>
    public string CodigoPostal { get; }

    /// <summary>El que se propone al facturarle.</summary>
    public string UsoCfdi { get; }

    /// <summary>
    /// El domicilio fiscal completo. null en el público en general, que solo lleva el código postal, y en los clientes que
    /// se dieron de alta antes de pedirlo: al editarlos, se pide.
    /// </summary>
    public Direccion? Domicilio { get; }

    /// <param name="domicilio">
    /// Completo; del público en general basta el código postal. Sus errores van en "domicilio.&lt;campo&gt;".
    /// </param>
    /// <param name="codigoPostalEnCatalogo">El código postal del domicilio en <c>c_CodigoPostal</c>, vigente, o null.</param>
    public static Resultado<DatosFiscales> Crear(
        string? rfc,
        string? nombreFiscal,
        string? regimenFiscal,
        string? usoCfdi,
        DireccionCapturada? domicilio,
        ClaveSat? codigoPostalEnCatalogo)
    {
        var rfcValido = Rfc.Crear(rfc);
        var nombre = nombreFiscal?.Trim() ?? string.Empty;
        var regimen = regimenFiscal?.Trim() ?? string.Empty;
        var uso = usoCfdi?.Trim().ToUpperInvariant() ?? string.Empty;
        var capturado = domicilio ?? new DireccionCapturada(null, null, null, null, null, null);
        var cp = capturado.CodigoPostal?.Trim() ?? string.Empty;
        var soloCodigoPostal = rfcValido is { EsExito: true, Valor.Valor: Rfc.PublicoEnGeneral } && capturado.SoloCodigoPostal;
        var direccion = soloCodigoPostal ? null : Direccion.Crear(capturado, codigoPostalEnCatalogo);
        var errorDelDomicilio = soloCodigoPostal
            ? ReglasDeCodigoPostal.RevisarForma(cp) ?? ReglasDeCodigoPostal.RevisarVigencia(cp, codigoPostalEnCatalogo)
            : direccion!.Error as ErrorDeValidacion;

        var errorDelRfc = rfcValido is { EsExito: true, Valor.Valor: Rfc.Extranjero }
            ? ErrorDeValidacion.EnCampo(
                "rfc", $"El RFC {Rfc.Extranjero} es de clientes extranjeros, que todavía no se pueden facturar aquí.")
            : rfcValido.Error;
        var errorDelNombre = nombre.Length is 0 or > LongitudMaximaDeNombre
            ? ErrorDeValidacion.EnCampo(
                "nombreFiscal", "El nombre fiscal es obligatorio y admite hasta 300 caracteres.")
            : null;

        return ErrorDeValidacion.Unir(
            errorDelRfc,
            errorDelNombre,
            ReglasDeRegimenFiscal.RevisarForma(regimen),
            RevisarFormaDelUso(uso),
            errorDelDomicilio?.Dentro(CampoDelDomicilio)) is { } error
            ? error
            : new DatosFiscales(rfcValido.Valor, nombre, regimen, cp, uso, direccion?.Valor);
    }

    /// <summary>Reconstruye los datos ya validados que vienen de la base de datos.</summary>
    internal static DatosFiscales Reconstituir(
        Rfc rfc, string nombreFiscal, string regimenFiscal, string codigoPostal, string usoCfdi, Direccion? domicilio) =>
        new(rfc, nombreFiscal, regimenFiscal, codigoPostal, usoCfdi, domicilio);

    /// <summary>
    /// null si el régimen y el uso están vigentes en los catálogos del SAT y aplican al tipo de persona del RFC. Recibe lo
    /// que encontró en cada catálogo (null: no existe o no está vigente). El código postal ya lo revisó <see cref="Crear"/>.
    /// Que el uso admita el régimen del cliente es RF-FIS-04, de Fiscal.
    /// </summary>
    public ErrorDeValidacion? RevisarEnCatalogos(ClaveSat? regimen, ClaveSat? uso) =>
        Rfc.Valor == Rfc.PublicoEnGeneral
            ? ErrorDeValidacion.Unir(
                RegimenFiscal == RegimenDelPublicoEnGeneral
                    ? null
                    : ErrorDeValidacion.EnCampo(
                        "regimenFiscal", $"El público en general lleva el régimen {RegimenDelPublicoEnGeneral}."),
                UsoCfdi == UsoDelPublicoEnGeneral
                    ? null
                    : ErrorDeValidacion.EnCampo(
                        "usoCfdi", $"El público en general lleva el uso de CFDI {UsoDelPublicoEnGeneral}."))
            : ErrorDeValidacion.Unir(ReglasDeRegimenFiscal.RevisarEnCatalogo(RegimenFiscal, Rfc, regimen), RevisarUso(uso));

    private static ErrorDeValidacion? RevisarFormaDelUso(string uso) =>
        uso switch
        {
            UsoDeNomina => ErrorDeValidacion.EnCampo(
                "usoCfdi", $"El uso {UsoDeNomina} es solo para recibos de nómina. Elige el que pide el cliente."),
            UsoDePagos => ErrorDeValidacion.EnCampo(
                "usoCfdi", $"El uso {UsoDePagos} es solo para recibos de pago. Elige el que pide el cliente."),
            _ when uso.Length is < 3 or > 4 || !uso.All(char.IsAsciiLetterOrDigit) => ErrorDeValidacion.EnCampo(
                "usoCfdi", "El uso de CFDI es la clave del catálogo del SAT, por ejemplo G03."),
            _ => null,
        };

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
}
