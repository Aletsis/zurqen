using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Empresas;

/// <summary>
/// Contribuyente emisor. Cada empresa ve solo sus propios datos.
/// La validación completa del RFC y los demás datos fiscales llega con RF-NUC-06 (S2); aquí solo se revisa la forma.
/// </summary>
public sealed class Empresa : Entidad
{
    private Empresa(string rfc, string razonSocial, string regimenFiscal, string codigoPostal)
    {
        Rfc = rfc;
        RazonSocial = razonSocial;
        RegimenFiscal = regimenFiscal;
        CodigoPostal = codigoPostal;
    }

    /// <summary>RFC: 12 caracteres para persona moral, 13 para persona física.</summary>
    public string Rfc { get; private set; }

    /// <summary>Nombre o razón social exactamente como aparece en la constancia de situación fiscal.</summary>
    public string RazonSocial { get; private set; }

    /// <summary>Clave del catálogo c_RegimenFiscal del SAT (por ejemplo 626, RESICO).</summary>
    public string RegimenFiscal { get; private set; }

    /// <summary>Código postal del domicilio fiscal (lugar de expedición).</summary>
    public string CodigoPostal { get; private set; }

    /// <summary>
    /// Ajuste de la empresa (RF-NUC-11): si está encendido, el número de empleado se exige al dar de alta y al editar
    /// a una persona; a quien aún no lo tiene no se le impide entrar. Nace apagado.
    /// </summary>
    public bool NumeroDeEmpleadoObligatorio { get; private set; }

    /// <summary>Regresa si cambió.</summary>
    public bool ExigirNumeroDeEmpleado(bool obligatorio)
    {
        if (NumeroDeEmpleadoObligatorio == obligatorio)
        {
            return false;
        }

        NumeroDeEmpleadoObligatorio = obligatorio;
        return true;
    }

    public static Resultado<Empresa> Crear(string? rfc, string? razonSocial, string? regimenFiscal, string? codigoPostal)
    {
        var errores = new Dictionary<string, string[]>();
        var rfcLimpio = rfc?.Trim().ToUpperInvariant() ?? string.Empty;
        var razon = razonSocial?.Trim() ?? string.Empty;
        var regimen = regimenFiscal?.Trim() ?? string.Empty;
        var cp = codigoPostal?.Trim() ?? string.Empty;

        if (rfcLimpio.Length is not (12 or 13))
        {
            errores["rfc"] = ["El RFC debe tener 12 caracteres (persona moral) o 13 (persona física)."];
        }

        if (razon.Length is 0 or > 300)
        {
            errores["razonSocial"] = ["La razón social es obligatoria y admite hasta 300 caracteres."];
        }

        if (regimen.Length != 3 || !regimen.All(char.IsAsciiDigit))
        {
            errores["regimenFiscal"] = ["El régimen fiscal es la clave de 3 dígitos del catálogo del SAT, por ejemplo 601."];
        }

        if (cp.Length != 5 || !cp.All(char.IsAsciiDigit))
        {
            errores["codigoPostal"] = ["El código postal debe tener 5 dígitos."];
        }

        return errores.Count > 0
            ? new ErrorDeValidacion(errores)
            : new Empresa(rfcLimpio, razon, regimen, cp);
    }
}
