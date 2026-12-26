using Zurqen.Comercial.Contratos.Clientes;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Facturacion.Dominio.Facturas;

/// <summary>Los datos fiscales de quien recibe la factura, como van en el CFDI.</summary>
public sealed record ReceptorDeFactura(Rfc Rfc, string NombreFiscal, string RegimenFiscal, string CodigoPostal);

/// <summary>Un cliente como estaba al guardar la factura: si después cambia, la factura no.</summary>
/// <param name="Id">null si es el público en general de una factura global.</param>
/// <param name="Nombre">Como lo conoce la empresa.</param>
/// <param name="Receptor">null si no tenía datos fiscales: se guarda el borrador, pero no se puede timbrar.</param>
public sealed record ClienteDeFactura(Guid? Id, string Nombre, ReceptorDeFactura? Receptor)
{
    public const string NombreDelPublicoEnGeneral = "Público en general";

    /// <summary>
    /// Quien recibe la factura global (RF-FAC-14): lleva el código postal de donde se expide, y así lo reconoce el SAT por su nombre.
    /// </summary>
    public static ClienteDeFactura PublicoEnGeneral(string codigoPostal) =>
        new(null, NombreDelPublicoEnGeneral, new ReceptorDeFactura(
            Rfc.Reconstituir(Rfc.PublicoEnGeneral), "PUBLICO EN GENERAL", "616", codigoPostal));

    public static ClienteDeFactura De(ClienteDeEmpresa cliente) =>
        new(
            cliente.Id,
            cliente.Nombre,
            cliente.DatosFiscales is { } f
                ? new ReceptorDeFactura(Rfc.Reconstituir(f.Rfc), f.NombreFiscal, f.RegimenFiscal, f.CodigoPostal)
                : null);
}
