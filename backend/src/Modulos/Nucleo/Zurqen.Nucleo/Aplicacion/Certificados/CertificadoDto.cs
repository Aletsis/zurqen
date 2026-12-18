using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Certificados;

namespace Zurqen.Nucleo.Aplicacion.Certificados;

/// <summary>Si el certificado sirve hoy (RF-NUC-07, RF-NUC-08).</summary>
public enum EstadoDeCertificado
{
    Vigente,

    /// <summary>Le quedan 30 días o menos: conviene renovarlo.</summary>
    PorVencer,

    Vencido,

    /// <summary>El RFC de la empresa cambió después de subirlo: ya no corresponde.</summary>
    DeOtroRfc,
}

/// <summary>
/// Los datos públicos del certificado. Nunca lleva el <c>.key</c> ni su contraseña, ni cifrados (RNF-SEG-03).
/// </summary>
/// <param name="DiasParaVencer">Días de calendario en el centro de México; negativo si ya venció.</param>
public sealed record CertificadoDto(
    string Numero,
    string Rfc,
    DateTimeOffset VigenteDesde,
    DateTimeOffset VigenteHasta,
    int DiasParaVencer,
    EstadoDeCertificado Estado)
{
    /// <summary>RF-NUC-07: se avisa 30 días antes.</summary>
    public const int DiasDeAviso = 30;

    internal static CertificadoDto De(Certificado c, Rfc empresa, DateTimeOffset ahora)
    {
        var dias = FechaDeMexico.De(c.VigenteHasta).DayNumber - FechaDeMexico.De(ahora).DayNumber;
        var estado = c switch
        {
            _ when c.Rfc != empresa => EstadoDeCertificado.DeOtroRfc,
            _ when ahora > c.VigenteHasta => EstadoDeCertificado.Vencido,
            _ when dias <= DiasDeAviso => EstadoDeCertificado.PorVencer,
            _ => EstadoDeCertificado.Vigente,
        };
        return new CertificadoDto(c.Numero, c.Rfc.Valor, c.VigenteDesde, c.VigenteHasta, dias, estado);
    }
}

/// <summary>El CSD y la e.firma en uso; null el que falte.</summary>
public sealed record CertificadosDto(CertificadoDto? Csd, CertificadoDto? EFirma);

/// <summary>El certificado en la bitácora (RF-NUC-05), sin nada secreto.</summary>
public sealed record CertificadoEnBitacora(
    string Numero, string Rfc, DateTimeOffset VigenteDesde, DateTimeOffset VigenteHasta)
{
    internal static CertificadoEnBitacora? De(Certificado? c) =>
        c is null ? null : new(c.Numero, c.Rfc.Valor, c.VigenteDesde, c.VigenteHasta);
}
