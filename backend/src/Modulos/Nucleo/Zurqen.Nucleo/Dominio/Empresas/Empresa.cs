using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Nucleo.Dominio.Empresas;

/// <summary>Contribuyente emisor. Cada empresa ve solo sus propios datos.</summary>
public sealed class Empresa : Entidad
{
    private Empresa(Rfc rfc, string razonSocial, string regimenFiscal, string codigoPostal)
    {
        Rfc = rfc;
        RazonSocial = razonSocial;
        RegimenFiscal = regimenFiscal;
        CodigoPostal = codigoPostal;
    }

    public Rfc Rfc { get; private set; }

    /// <summary>Nombre o razón social exactamente como aparece en la constancia de situación fiscal.</summary>
    public string RazonSocial { get; private set; }

    /// <summary>Clave del catálogo c_RegimenFiscal del SAT (por ejemplo 626, RESICO).</summary>
    public string RegimenFiscal { get; private set; }

    /// <summary>Código postal del domicilio fiscal; el de expedición es de cada sucursal (S2, D10).</summary>
    public string CodigoPostal { get; private set; }

    /// <summary>Null mientras no se suba uno (RF-NUC-10).</summary>
    public Logotipo? Logotipo { get; private set; }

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

    /// <summary>
    /// Alta con los datos revisados solo en su forma: al crear la empresa inicial puede no haber catálogos del SAT
    /// todavía. <see cref="ActualizarDatosFiscales"/> sí los revisa.
    /// </summary>
    public static Resultado<Empresa> Crear(string? rfc, string? razonSocial, string? regimenFiscal, string? codigoPostal) =>
        DatosFiscales.Crear(rfc, razonSocial, regimenFiscal, codigoPostal)
            .Mapear(d => new Empresa(d.Rfc, d.RazonSocial, d.RegimenFiscal, d.CodigoPostal));

    /// <summary>
    /// Cambia los datos fiscales (RF-NUC-06) si el régimen y el código postal están vigentes y son compatibles con el
    /// RFC. Regresa si cambió algo.
    /// </summary>
    /// <param name="regimen">La clave del régimen en el catálogo, o null si no está vigente.</param>
    /// <param name="codigoPostal">La clave del código postal en el catálogo, o null si no está vigente.</param>
    public Resultado<bool> ActualizarDatosFiscales(DatosFiscales datos, ClaveSat? regimen, ClaveSat? codigoPostal)
    {
        if (datos.RevisarEnCatalogos(regimen, codigoPostal) is { } error)
        {
            return error;
        }

        if ((datos.Rfc, datos.RazonSocial, datos.RegimenFiscal, datos.CodigoPostal)
            == (Rfc, RazonSocial, RegimenFiscal, CodigoPostal))
        {
            return false;
        }

        Rfc = datos.Rfc;
        RazonSocial = datos.RazonSocial;
        RegimenFiscal = datos.RegimenFiscal;
        CodigoPostal = datos.CodigoPostal;
        return true;
    }

    /// <summary>Pone el logotipo y regresa el anterior, para borrar su archivo.</summary>
    public Logotipo? CambiarLogotipo(Logotipo logotipo)
    {
        var anterior = Logotipo;
        Logotipo = logotipo;
        return anterior;
    }
}
