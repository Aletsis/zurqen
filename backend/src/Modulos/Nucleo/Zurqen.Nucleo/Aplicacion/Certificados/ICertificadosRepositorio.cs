using Zurqen.Nucleo.Dominio.Certificados;

namespace Zurqen.Nucleo.Aplicacion.Certificados;

/// <summary>CSD y e.firma de la empresa activa. El filtro por empresa lo aplica RLS, no el repositorio.</summary>
public interface ICertificadosRepositorio
{
    /// <summary>Los activos, a lo más uno de cada tipo. Solo para leer.</summary>
    Task<IReadOnlyList<Certificado>> ListarActivosAsync(CancellationToken ct);

    /// <summary>En seguimiento: sus cambios se guardan con la unidad de trabajo.</summary>
    Task<Certificado?> ObtenerActivoParaCambiarAsync(TipoDeCertificado tipo, CancellationToken ct);

    /// <summary>
    /// Espera a que termine cualquier otro cambio en la empresa y bloquea los siguientes hasta guardar. Va antes de leer:
    /// dos altas simultáneas no deben dejar dos certificados activos ni el de un RFC que acaba de cambiar.
    /// </summary>
    Task BloquearAsync(CancellationToken ct);

    void Agregar(Certificado certificado);
}
