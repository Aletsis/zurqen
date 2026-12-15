using Zurqen.Nucleo.Dominio.Comun;

namespace Zurqen.Nucleo.Dominio.Empresas;

/// <summary>
/// Contribuyente emisor. Cada empresa ve solo sus propios datos.
/// La validación del RFC y los demás datos fiscales llega con RF-NUC-06 (S2).
/// </summary>
public sealed class Empresa : Entidad
{
    public Empresa(string rfc, string razonSocial, string regimenFiscal, string codigoPostal)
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
}
