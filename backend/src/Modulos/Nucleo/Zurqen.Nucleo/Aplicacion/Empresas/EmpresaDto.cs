using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Empresas;

namespace Zurqen.Nucleo.Aplicacion.Empresas;

/// <summary>Datos fiscales de la empresa activa (RF-NUC-06) y su logotipo, si tiene (RF-NUC-10).</summary>
public sealed record EmpresaDto(
    string Rfc, string RazonSocial, string RegimenFiscal, string CodigoPostal, LogotipoDto? Logotipo)
{
    internal static EmpresaDto De(Empresa e) => new(
        e.Rfc.Valor,
        e.RazonSocial,
        e.RegimenFiscal,
        e.CodigoPostal,
        e.Logotipo is { } l ? new LogotipoDto(l.Version, l.TipoDeContenido, l.Bytes) : null);
}

/// <param name="Version">Cambia con cada logotipo; va en la dirección de la imagen para no mostrar la anterior.</param>
public sealed record LogotipoDto(string Version, string TipoDeContenido, int Bytes);

public sealed record ObtenerEmpresa;

public sealed class ObtenerEmpresaManejador(IEmpresaActual empresaActual, IEmpresasRepositorio empresas)
    : IManejador<ObtenerEmpresa, EmpresaDto>
{
    public async Task<Resultado<EmpresaDto>> ManejarAsync(ObtenerEmpresa solicitud, CancellationToken ct) =>
        EmpresaDto.De(await empresas.ObtenerActivaAsync(empresaActual, ct));
}
