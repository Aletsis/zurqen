using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Dominio.Pac;

namespace Zurqen.Facturacion.Aplicacion.Timbrado;

/// <summary>Una factura que espera al PAC, con la cuenta y el XML sellado que le tocan. Sin sus partidas, que aquí no hacen falta.</summary>
public sealed record FacturaEnTurno(Factura Factura, CuentaDePac Cuenta, Comprobante Comprobante);

/// <summary>
/// Lo que el Worker lee y guarda para timbrar en la empresa activa. Cada lectura empieza una transacción nueva y vuelve a leer de la
/// base: entre una y otra se habla con el PAC, y no se dejan filas bloqueadas mientras contesta.
/// </summary>
public interface ITimbradoRepositorio
{
    /// <summary>
    /// La que lleva más tiempo en turno, bloqueada; null si no hay. Se salta las que otro Worker está mandando y las de cuentas en
    /// pausa, salvo que haya que marcarlas como vencidas.
    /// </summary>
    Task<FacturaEnTurno?> TomarSiguienteAsync(DateTimeOffset ahora, CancellationToken ct);

    /// <summary>La misma, bloqueada junto con su cuenta, para guardar lo que contestó el PAC.</summary>
    Task<FacturaEnTurno> ObtenerParaResolverAsync(Guid facturaId, CancellationToken ct);

    /// <summary>La cuenta, en seguimiento y bloqueada en la transacción que ya está abierta.</summary>
    Task<CuentaDePac> ObtenerCuentaParaCambiarAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Las cuentas anteriores que ya no tienen nada por timbrar y todavía guardan sus credenciales, bloqueadas.
    /// </summary>
    Task<IReadOnlyList<CuentaDePac>> ListarCuentasTerminadasAsync(CancellationToken ct);

    void Agregar(Timbre timbre);
}
