using Zurqen.Compartido.Aplicacion;
using Zurqen.Facturacion.Aplicacion.Archivos;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>Facturas de la empresa activa. El filtro por empresa lo aplica RLS, no el repositorio.</summary>
public interface IFacturasRepositorio
{
    /// <summary>Con sus partidas e impuestos. Solo para leer: sus cambios no se guardan.</summary>
    Task<Factura?> ObtenerAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Con sus partidas e impuestos, en seguimiento y bloqueada hasta guardar: dos ediciones a la vez no deben mezclar sus
    /// partidas.
    /// </summary>
    Task<Factura?> ObtenerParaCambiarAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Lee hasta <see cref="SolicitudDePagina.CantidadALeer"/> facturas, sin sus partidas, que contienen cada una de las
    /// <paramref name="palabras"/> en su folio o en los nombres o el RFC de su cliente, de la más reciente a la más antigua.
    /// </summary>
    /// <param name="porAtender">Solo las rechazadas, las vencidas y las detenidas por la cuenta del PAC.</param>
    Task<IReadOnlyList<Factura>> ListarAsync(
        IReadOnlyList<string> palabras, bool porAtender, SolicitudDePagina pagina, CancellationToken ct);

    /// <summary>El timbre de una factura Timbrada, sin su XML.</summary>
    Task<TimbreDto?> ObtenerTimbreAsync(Guid facturaId, CancellationToken ct);

    /// <summary>Lo que hace falta para entregarla, con su XML; null si no existe o no está timbrada.</summary>
    Task<FacturaTimbrada?> ObtenerTimbradaAsync(Guid facturaId, CancellationToken ct);

    void Agregar(Factura factura);

    void Agregar(Comprobante comprobante);

    /// <summary>Con sus partidas. Solo un borrador: lo ya timbrado nunca se borra.</summary>
    void Eliminar(Factura factura);
}
