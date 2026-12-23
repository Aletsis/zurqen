using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Contratos.Empresas;

/// <summary>Los datos fiscales de la empresa activa, como van en el emisor de un CFDI (RF-NUC-06).</summary>
/// <param name="RazonSocial">Como aparece en su constancia de situación fiscal.</param>
/// <param name="RegimenFiscal">Su clave en <c>c_RegimenFiscal</c>.</param>
public sealed record EmisorDeEmpresa(Rfc Rfc, string RazonSocial, string RegimenFiscal);

/// <summary>
/// La empresa activa para los demás módulos. El lugar de expedición no está aquí: es el código postal de la sucursal
/// (<see cref="Sucursales.IConsultaSucursales"/>).
/// </summary>
public interface IConsultaEmpresa
{
    Task<EmisorDeEmpresa> ObtenerEmisorAsync(CancellationToken ct);
}
