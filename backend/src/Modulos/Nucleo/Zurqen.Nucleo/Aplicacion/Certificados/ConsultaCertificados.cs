using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Contratos.Certificados;
using Zurqen.Nucleo.Dominio.Certificados;

namespace Zurqen.Nucleo.Aplicacion.Certificados;

/// <summary>Lo que los demás módulos consultan del CSD (RF-NUC-07).</summary>
public sealed class ConsultaCertificados(CsdParaSellar csd) : IConsultaCertificados
{
    public async Task<ErrorDeRegla?> RevisarCsdAsync(CancellationToken ct) => (await csd.ObtenerAsync(ct)).Error as ErrorDeRegla;
}

/// <summary>El CSD activo de la empresa, si hoy sirve para sellar.</summary>
public sealed class CsdParaSellar(
    IEmpresaActual actual, IEmpresasRepositorio empresas, ICertificadosRepositorio certificados, TimeProvider reloj)
{
    private const string DondeSubirlo = "en Configuración › CSD y e.firma";

    public async Task<Resultado<Certificado>> ObtenerAsync(CancellationToken ct)
    {
        var empresa = await empresas.ObtenerActivaAsync(actual, ct);
        var csd = (await certificados.ListarActivosAsync(ct)).SingleOrDefault(c => c.Tipo == TipoDeCertificado.Csd);
        return csd is null
            ? new ErrorDeRegla($"La empresa no tiene CSD. Súbelo {DondeSubirlo}.")
            : CertificadoDto.De(csd, empresa.Rfc, reloj.GetUtcNow()).Estado switch
            {
                EstadoDeCertificado.Vencido => new ErrorDeRegla($"El CSD de la empresa ya venció. Sube uno vigente {DondeSubirlo}."),
                EstadoDeCertificado.DeOtroRfc => new ErrorDeRegla(
                    $"El CSD es del RFC {csd.Rfc} y la empresa tiene el RFC {empresa.Rfc}. Sube el que corresponde {DondeSubirlo}."),
                _ => csd,
            };
    }
}
