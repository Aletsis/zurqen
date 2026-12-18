namespace Zurqen.Compartido.Dominio.CatalogosSat;

/// <summary>
/// El régimen fiscal de la empresa (RF-NUC-06) y el de un cliente (RF-COM-01) se revisan igual: primero la forma y
/// después que esté vigente en <c>c_RegimenFiscal</c> y aplique al tipo de persona del RFC. Los errores van en el campo
/// regimenFiscal.
/// </summary>
public static class ReglasDeRegimenFiscal
{
    public static ErrorDeValidacion? RevisarForma(string regimen) =>
        regimen.Length != 3 || !regimen.All(char.IsAsciiDigit)
            ? ErrorDeValidacion.EnCampo(
                "regimenFiscal", "El régimen fiscal es la clave de 3 dígitos del catálogo del SAT, por ejemplo 601.")
            : null;

    /// <param name="enCatalogo">La clave encontrada en el catálogo, o null si no existe o no está vigente.</param>
    public static ErrorDeValidacion? RevisarEnCatalogo(string regimen, Rfc rfc, ClaveSat? enCatalogo) =>
        enCatalogo switch
        {
            null => ErrorDeValidacion.EnCampo(
                "regimenFiscal", $"El régimen fiscal {regimen} no está vigente en el catálogo del SAT."),
            _ when !enCatalogo.AplicaA(rfc) => ErrorDeValidacion.EnCampo(
                "regimenFiscal",
                $"El régimen {enCatalogo.Clave} ({enCatalogo.Descripcion}) no aplica a una persona "
                + $"{(rfc.EsPersonaMoral ? "moral" : "física")}, que es lo que indica el RFC."),
            _ => null,
        };
}
