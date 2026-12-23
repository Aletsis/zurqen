using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Contratos.Empresas;

namespace Zurqen.Nucleo.Aplicacion.Empresas;

/// <summary>Lo que los demás módulos consultan de la empresa activa.</summary>
public sealed class ConsultaEmpresa(IEmpresasRepositorio empresas, IEmpresaActual actual) : IConsultaEmpresa
{
    public async Task<EmisorDeEmpresa> ObtenerEmisorAsync(CancellationToken ct)
    {
        var empresa = await empresas.ObtenerActivaAsync(actual, ct);
        return new EmisorDeEmpresa(empresa.Rfc, empresa.RazonSocial, empresa.RegimenFiscal);
    }
}
