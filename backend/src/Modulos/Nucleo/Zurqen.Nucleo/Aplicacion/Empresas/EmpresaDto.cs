using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Nucleo.Dominio.Empresas;

namespace Zurqen.Nucleo.Aplicacion.Empresas;

/// <summary>Datos fiscales de la empresa activa (RF-NUC-06) y su logotipo, si tiene (RF-NUC-10).</summary>
/// <param name="CodigoPostal">El de su domicilio fiscal, el único dato del domicilio que lleva el CFDI.</param>
/// <param name="Domicilio">null si falta capturarlo; al guardar los datos fiscales se pide.</param>
/// <param name="SinRetencionDeIsr">El SAT la marcó como no obligada a que le retengan ISR (RF-FIS-03).</param>
/// <param name="EstimuloFronterizo">En qué frontera tiene el estímulo de IVA de 8 % (RF-FIS-05).</param>
public sealed record EmpresaDto(
    string Rfc,
    string RazonSocial,
    string RegimenFiscal,
    string CodigoPostal,
    DireccionDto? Domicilio,
    bool SinRetencionDeIsr,
    EstimuloFronterizo EstimuloFronterizo,
    LogotipoDto? Logotipo)
{
    internal static EmpresaDto De(Empresa e) => new(
        e.Rfc.Valor,
        e.RazonSocial,
        e.RegimenFiscal,
        e.CodigoPostal,
        e.Domicilio is { } d ? DireccionDto.De(d) : null,
        e.SinRetencionDeIsr,
        e.EstimuloFronterizo,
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
