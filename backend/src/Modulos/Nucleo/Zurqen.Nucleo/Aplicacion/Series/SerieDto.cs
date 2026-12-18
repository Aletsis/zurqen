using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Dominio.Series;
using Zurqen.Nucleo.Dominio.Sucursales;

namespace Zurqen.Nucleo.Aplicacion.Series;

/// <param name="SiguienteFolio">El que llevará el próximo documento; en 1 todavía se puede cambiar el prefijo.</param>
/// <param name="Predeterminada">Si es la que se propone para su tipo de documento en su sucursal.</param>
public sealed record SerieDto(
    Guid Id,
    Guid SucursalId,
    TipoDocumento TipoDocumento,
    string Prefijo,
    long SiguienteFolio,
    bool Activa,
    bool Predeterminada)
{
    public static SerieDto Desde(Serie s) =>
        new(s.Id, s.SucursalId, s.TipoDocumento, s.Prefijo.Valor, s.SiguienteFolio, s.Activa, s.Predeterminada);
}

/// <summary>La serie en la bitácora (RF-NUC-05), con la clave de su sucursal.</summary>
public sealed record SerieEnBitacora(
    string Sucursal, TipoDocumento TipoDocumento, string Prefijo, bool Activa, bool Predeterminada)
{
    internal static SerieEnBitacora De(Serie s, Sucursal sucursal) =>
        new(sucursal.Clave, s.TipoDocumento, s.Prefijo.Valor, s.Activa, s.Predeterminada);
}

internal static class ErroresDeSeries
{
    public static ErrorNoEncontrado NoExiste() => new("La serie no existe.");

    public static ErrorDeConflicto Duplicada(TipoDocumento tipo, Prefijo prefijo) =>
        new($"Ya hay otra serie {prefijo} para {tipo.EnPlural()} en la empresa.");
}
