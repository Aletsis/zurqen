namespace Zurqen.Compartido.Dominio.CatalogosSat;

/// <summary>
/// El uso de CFDI de un cliente (RF-COM-01) y el de una factura (RF-FIS-04) se revisan igual: primero la forma y después que
/// esté vigente en <c>c_UsoCFDI</c> y aplique al tipo de persona y al régimen de quien recibe. Los errores van en el campo
/// usoCfdi.
/// </summary>
public static class ReglasDeUsoDeCfdi
{
    /// <summary>Solo para CFDI de nómina: nunca es el uso de una factura a un cliente.</summary>
    public const string Nomina = "CN01";

    /// <summary>Solo para recibos de pago: lo pone ZURQEN al emitirlos, no el cliente.</summary>
    public const string Pagos = "CP01";

    public static ErrorDeValidacion? RevisarForma(string uso) =>
        uso switch
        {
            Nomina => EnUso($"El uso {Nomina} es solo para recibos de nómina. Elige el que pide el cliente."),
            Pagos => EnUso($"El uso {Pagos} es solo para recibos de pago. Elige el que pide el cliente."),
            _ when uso.Length is < 3 or > 4 || !uso.All(char.IsAsciiLetterOrDigit) =>
                EnUso("El uso de CFDI es la clave del catálogo del SAT, por ejemplo G03."),
            _ => null,
        };

    /// <param name="regimen">
    /// El régimen de quien recibe, como está en el catálogo; null si no está vigente: ese es otro error y no se compara.
    /// </param>
    /// <param name="enCatalogo">La clave encontrada en el catálogo, o null si no existe o no está vigente.</param>
    public static ErrorDeValidacion? RevisarEnCatalogo(string uso, Rfc rfc, ClaveSat? regimen, ClaveSat? enCatalogo) =>
        enCatalogo switch
        {
            null => EnUso($"El uso de CFDI {uso} no está vigente en el catálogo del SAT."),
            _ when !enCatalogo.AplicaA(rfc) => EnUso(
                $"El uso {enCatalogo.Clave} ({enCatalogo.Descripcion}) no aplica a una persona "
                + $"{(rfc.EsPersonaMoral ? "moral" : "física")}, que es lo que indica el RFC."),
            _ when regimen is not null && !AdmiteRegimen(enCatalogo, regimen.Clave) => EnUso(
                $"El uso {enCatalogo.Clave} ({enCatalogo.Descripcion}) no se admite con el régimen fiscal {regimen.Clave}. Elige otro uso."),
            _ => null,
        };

    private static bool AdmiteRegimen(ClaveSat uso, string regimen) =>
        uso.Atributos.GetValueOrDefault("regimenesReceptor", string.Empty).Split(',').Contains(regimen);

    private static ErrorDeValidacion EnUso(string mensaje) => ErrorDeValidacion.EnCampo("usoCfdi", mensaje);
}
