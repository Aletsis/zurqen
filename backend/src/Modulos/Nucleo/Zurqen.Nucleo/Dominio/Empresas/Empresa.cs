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

    /// <summary>Las columnas de <see cref="Domicilio"/>, menos <see cref="CodigoPostal"/>.</summary>
    public DireccionSinCodigoPostal? RestoDelDomicilio { get; private set; }

    /// <summary>
    /// El domicilio fiscal completo. null en la empresa recién creada y en las de antes de pedirlo, que solo tienen el código
    /// postal: al guardar los datos fiscales, se pide. El CFDI solo lleva el código postal.
    /// </summary>
    public Direccion? Domicilio => RestoDelDomicilio?.Con(CodigoPostal);

    /// <summary>
    /// El SAT la tiene marcada como no obligada a que le retengan ISR (RF-FIS-03): sus facturas no llevan esa retención. Solo
    /// puede estarlo una persona física en RESICO.
    /// </summary>
    public bool SinRetencionDeIsr { get; private set; }

    /// <summary>
    /// En qué frontera tiene el estímulo que le permite cobrar IVA de 8 % (RF-FIS-05). Lo indica la empresa, y al facturar se
    /// revisa contra el código postal de la sucursal.
    /// </summary>
    public EstimuloFronterizo EstimuloFronterizo { get; private set; }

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
        DatosFiscales.SinDomicilio(rfc, razonSocial, regimenFiscal, codigoPostal)
            .Mapear(d => new Empresa(d.Rfc, d.RazonSocial, d.RegimenFiscal, d.CodigoPostal));

    /// <summary>
    /// Cambia los datos fiscales (RF-NUC-06) si el régimen está vigente y es compatible con el RFC. Regresa si cambió algo.
    /// </summary>
    /// <param name="regimen">La clave del régimen en el catálogo, o null si no está vigente.</param>
    public Resultado<bool> ActualizarDatosFiscales(DatosFiscales datos, ClaveSat? regimen)
    {
        if (datos.RevisarEnCatalogos(regimen) is { } error)
        {
            return error;
        }

        // Al dejar RESICO, la marca ya no significa nada: no debe reaparecer si algún día regresa.
        var sinRetencion = datos.SinRetencionDeIsr
            && ReglasDeRetencion.EsResicoDePersonaFisica(datos.Rfc, datos.RegimenFiscal);
        if ((datos.Rfc, datos.RazonSocial, datos.RegimenFiscal, datos.CodigoPostal, datos.Domicilio, sinRetencion, datos.EstimuloFronterizo)
            == (Rfc, RazonSocial, RegimenFiscal, CodigoPostal, Domicilio, SinRetencionDeIsr, EstimuloFronterizo))
        {
            return false;
        }

        Rfc = datos.Rfc;
        RazonSocial = datos.RazonSocial;
        RegimenFiscal = datos.RegimenFiscal;
        CodigoPostal = datos.CodigoPostal;
        RestoDelDomicilio = datos.Domicilio is { } domicilio ? DireccionSinCodigoPostal.De(domicilio) : null;
        SinRetencionDeIsr = sinRetencion;
        EstimuloFronterizo = datos.EstimuloFronterizo;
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
