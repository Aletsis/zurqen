using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Contratos.Empresas;

namespace Zurqen.Nucleo.Aplicacion.Empresas;

/// <summary>Lo que los demás módulos consultan de la empresa activa.</summary>
public sealed class ConsultaEmpresa(IEmpresasRepositorio empresas, IEmpresaActual actual, IAlmacenArchivos archivos)
    : IConsultaEmpresa
{
    public async Task<EmisorDeEmpresa> ObtenerEmisorAsync(CancellationToken ct)
    {
        var empresa = await empresas.ObtenerActivaAsync(actual, ct);
        return new EmisorDeEmpresa(
            empresa.Rfc, empresa.RazonSocial, empresa.RegimenFiscal, empresa.SinRetencionDeIsr, empresa.EstimuloFronterizo);
    }

    public async Task<LogotipoDeEmpresa?> ObtenerLogotipoAsync(CancellationToken ct)
    {
        var empresa = await empresas.ObtenerActivaAsync(actual, ct);
        return empresa.Logotipo is { } logotipo && await archivos.LeerAsync(logotipo.Archivo, ct) is { } contenido
            ? new LogotipoDeEmpresa(contenido, Path.GetExtension(logotipo.Archivo).TrimStart('.'))
            : null;
    }
}
