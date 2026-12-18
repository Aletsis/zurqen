namespace Zurqen.Nucleo.Dominio.Certificados;

/// <summary>Para qué emitió el SAT el certificado.</summary>
public enum TipoDeCertificado
{
    /// <summary>Certificado de Sello Digital: sella los CFDI (RF-NUC-07).</summary>
    Csd,

    /// <summary>e.firma (FIEL): solo para entrar a los servicios del SAT, nunca para sellar (RF-NUC-08).</summary>
    EFirma,
}
