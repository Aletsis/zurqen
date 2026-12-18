using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Dominio.Certificados;

namespace Zurqen.Nucleo.Aplicacion.Certificados;

/// <summary>El CSD y la e.firma en uso de la empresa activa, con los días que les quedan (RF-NUC-07).</summary>
public sealed record ObtenerCertificados;

public sealed class ObtenerCertificadosManejador(
    IEmpresaActual empresaActual,
    IEmpresasRepositorio empresas,
    ICertificadosRepositorio certificados,
    TimeProvider reloj)
    : IManejador<ObtenerCertificados, CertificadosDto>
{
    public async Task<Resultado<CertificadosDto>> ManejarAsync(ObtenerCertificados solicitud, CancellationToken ct)
    {
        var empresa = await empresas.ObtenerActivaAsync(empresaActual, ct);
        var activos = await certificados.ListarActivosAsync(ct);
        var ahora = reloj.GetUtcNow();

        CertificadoDto? De(TipoDeCertificado tipo) => activos.SingleOrDefault(c => c.Tipo == tipo) is { } c
            ? CertificadoDto.De(c, empresa.Rfc, ahora)
            : null;

        return new CertificadosDto(De(TipoDeCertificado.Csd), De(TipoDeCertificado.EFirma));
    }
}
