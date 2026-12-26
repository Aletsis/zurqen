using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Contratos.Sucursales;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>Si se puede facturar en la sucursal y con la serie elegidas, sea la factura de un cliente o la global.</summary>
internal static class LugarDeFactura
{
    public static ErrorDeValidacion? RevisarSucursal(SucursalDeEmpresa? sucursal, Factura? guardada) =>
        sucursal switch
        {
            null => ErrorDeValidacion.EnCampo("sucursalId", "Elige la sucursal que factura."),
            { Activa: false } when guardada?.SucursalId != sucursal.Id =>
                ErrorDeValidacion.EnCampo("sucursalId", $"{sucursal.Nombre} está desactivada. Elige otra sucursal."),
            _ => null,
        };

    public static ErrorDeValidacion? RevisarSerie(SerieDeEmpresa? serie, SucursalDeEmpresa? sucursal, Factura? guardada) =>
        serie switch
        {
            null => ErrorDeValidacion.EnCampo("serieId", "Elige la serie de folios."),
            { TipoDocumento: not TipoDocumento.Factura } =>
                ErrorDeValidacion.EnCampo("serieId", $"La serie {serie.Prefijo} no es de facturas. Elige otra serie."),
            _ when sucursal is not null && serie.SucursalId != sucursal.Id =>
                ErrorDeValidacion.EnCampo("serieId", $"La serie {serie.Prefijo} no es de {sucursal.Nombre}. Elige otra serie."),
            { Activa: false } when guardada?.SerieId != serie.Id =>
                ErrorDeValidacion.EnCampo("serieId", $"La serie {serie.Prefijo} está desactivada. Elige otra serie."),
            _ => null,
        };
}
