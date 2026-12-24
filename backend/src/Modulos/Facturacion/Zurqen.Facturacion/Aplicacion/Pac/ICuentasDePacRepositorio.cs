using Zurqen.Facturacion.Dominio.Pac;

namespace Zurqen.Facturacion.Aplicacion.Pac;

/// <summary>Las cuentas de PAC de la empresa activa. El filtro por empresa lo aplica RLS, no el repositorio.</summary>
public interface ICuentasDePacRepositorio
{
    /// <summary>La cuenta con la que se emite; null si la empresa no ha configurado su PAC. Solo para leer.</summary>
    Task<CuentaDePac?> ObtenerActivaAsync(CancellationToken ct);

    /// <summary>
    /// La misma, y nadie la cambia hasta guardar: así ninguna factura se queda con una cuenta que se acaba de dejar.
    /// </summary>
    Task<CuentaDePac?> ObtenerActivaParaEmitirAsync(CancellationToken ct);

    /// <summary>Una cuenta, aunque ya no esté activa. Solo para leer.</summary>
    Task<CuentaDePac> ObtenerAsync(Guid id, CancellationToken ct);

    /// <summary>Todas, en seguimiento y bloqueadas hasta guardar.</summary>
    Task<IReadOnlyList<CuentaDePac>> ListarParaCambiarAsync(CancellationToken ct);

    void Agregar(CuentaDePac cuenta);
}
