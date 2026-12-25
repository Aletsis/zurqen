namespace Zurqen.Compartido.Dominio.CatalogosSat;

/// <summary>
/// En qué frontera tiene la empresa el estímulo que le permite cobrar IVA de 8 % (RF-FIS-05). ZURQEN no puede consultarlo en el
/// SAT: lo indica la empresa. Se guarda y viaja por nombre: no se renombra.
/// </summary>
public enum EstimuloFronterizo
{
    Ninguno,
    Norte,
    Sur,
    Ambos,
}

/// <summary>Cuándo se puede facturar con IVA de 8 % (RF-FIS-05), con lo que publica el SAT en sus catálogos.</summary>
public static class ReglasDeEstimuloFronterizo
{
    /// <summary>La tasa que solo existe con el estímulo.</summary>
    public const decimal TasaDeIva = 0.08m;

    /// <summary>En <c>c_CodigoPostal</c> y en <c>c_ClaveProdServ</c>.</summary>
    private const string Atributo = "estimuloFranjaFronteriza";

    /// <summary>null si desde ese código postal se puede facturar con 8 %; si no, por qué no.</summary>
    /// <param name="codigoPostal">El de expedición, vigente en el catálogo.</param>
    public static string? RevisarExpedicion(EstimuloFronterizo estimulo, ClaveSat codigoPostal) =>
        (codigoPostal.Atributos.GetValueOrDefault(Atributo), estimulo) switch
        {
            ("1", EstimuloFronterizo.Norte or EstimuloFronterizo.Ambos) => null,
            ("2", EstimuloFronterizo.Sur or EstimuloFronterizo.Ambos) => null,
            ("1", _) => $"El código postal {codigoPostal.Clave} es de la frontera norte y la empresa no indicó ese estímulo.",
            ("2", _) => $"El código postal {codigoPostal.Clave} es de la frontera sur y la empresa no indicó ese estímulo.",
            _ => $"El código postal {codigoPostal.Clave} no está en la región fronteriza: desde ahí no se factura con IVA de 8 %.",
        };

    /// <summary>Si la clave de producto o servicio se puede vender con 8 %. Casi todas, menos software, inmuebles y otras.</summary>
    public static bool AdmiteProducto(ClaveSat claveProdServ) => claveProdServ.Atributos.GetValueOrDefault(Atributo) == "1";
}
