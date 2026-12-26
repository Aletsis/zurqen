using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Nucleo.Contratos.Empresas;

/// <summary>Los datos fiscales de la empresa activa, como van en el emisor de un CFDI (RF-NUC-06).</summary>
/// <param name="RazonSocial">Como aparece en su constancia de situación fiscal.</param>
/// <param name="RegimenFiscal">Su clave en <c>c_RegimenFiscal</c>.</param>
/// <param name="SinRetencionDeIsr">El SAT la marcó como no obligada a que le retengan ISR (RF-FIS-03).</param>
/// <param name="EstimuloFronterizo">Con el que puede facturar IVA de 8 % (RF-FIS-05).</param>
public sealed record EmisorDeEmpresa(
    Rfc Rfc,
    string RazonSocial,
    string RegimenFiscal,
    bool SinRetencionDeIsr = false,
    EstimuloFronterizo EstimuloFronterizo = EstimuloFronterizo.Ninguno);

/// <summary>La imagen del logotipo de la empresa activa (RF-NUC-10).</summary>
/// <param name="Extension">La de su archivo, sin punto: png o jpg.</param>
public sealed record LogotipoDeEmpresa(byte[] Contenido, string Extension);

/// <summary>
/// La empresa activa para los demás módulos. El lugar de expedición no está aquí: es el código postal de la sucursal
/// (<see cref="Sucursales.IConsultaSucursales"/>).
/// </summary>
public interface IConsultaEmpresa
{
    Task<EmisorDeEmpresa> ObtenerEmisorAsync(CancellationToken ct);

    /// <summary>
    /// El de hoy, o null si no tiene. Al cambiarlo se borra el anterior: un documento que lo lleve guarda su propia copia.
    /// </summary>
    Task<LogotipoDeEmpresa?> ObtenerLogotipoAsync(CancellationToken ct);
}
