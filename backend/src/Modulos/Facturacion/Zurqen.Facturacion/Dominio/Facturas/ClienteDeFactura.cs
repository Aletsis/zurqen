using Zurqen.Comercial.Contratos.Clientes;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Facturacion.Dominio.Facturas;

/// <summary>Los datos fiscales de quien recibe la factura, como van en el CFDI.</summary>
public sealed record ReceptorDeFactura(Rfc Rfc, string NombreFiscal, string RegimenFiscal, string CodigoPostal);

/// <summary>Un cliente como estaba al guardar la factura: si después cambia, la factura no.</summary>
/// <param name="Nombre">Como lo conoce la empresa.</param>
/// <param name="Receptor">null si no tenía datos fiscales: se guarda el borrador, pero no se puede timbrar.</param>
public sealed record ClienteDeFactura(Guid Id, string Nombre, ReceptorDeFactura? Receptor)
{
    public static ClienteDeFactura De(ClienteDeEmpresa cliente) =>
        new(
            cliente.Id,
            cliente.Nombre,
            cliente.DatosFiscales is { } f
                ? new ReceptorDeFactura(Rfc.Reconstituir(f.Rfc), f.NombreFiscal, f.RegimenFiscal, f.CodigoPostal)
                : null);
}
