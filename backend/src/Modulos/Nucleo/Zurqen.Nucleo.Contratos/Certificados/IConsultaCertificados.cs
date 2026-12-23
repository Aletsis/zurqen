using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Contratos.Certificados;

/// <summary>El CSD de la empresa activa para los demás módulos (RF-NUC-07). Nunca da el certificado ni su llave.</summary>
public interface IConsultaCertificados
{
    /// <summary>Por qué hoy no se puede sellar una factura (sin CSD, vencido o de otro RFC), o null si se puede.</summary>
    Task<ErrorDeRegla?> RevisarCsdAsync(CancellationToken ct);
}
