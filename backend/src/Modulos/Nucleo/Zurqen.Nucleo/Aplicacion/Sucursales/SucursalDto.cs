using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Sucursales;

namespace Zurqen.Nucleo.Aplicacion.Sucursales;

/// <param name="CodigoPostal">Código postal de expedición: el de su dirección.</param>
/// <param name="Direccion">null si falta capturarla; al editar la sucursal se pide.</param>
public sealed record SucursalDto(
    Guid Id, string Clave, string Nombre, string CodigoPostal, DireccionDto? Direccion, bool Activa)
{
    internal static SucursalDto De(Sucursal s) => new(
        s.Id, s.Clave, s.Nombre, s.CodigoPostal, s.Direccion is { } d ? DireccionDto.De(d) : null, s.Activa);
}

/// <summary>La sucursal en la bitácora (RF-NUC-05).</summary>
public sealed record SucursalEnBitacora(
    string Clave, string Nombre, string CodigoPostal, DireccionDto? Direccion, bool Activa)
{
    internal static SucursalEnBitacora De(Sucursal s) => new(
        s.Clave, s.Nombre, s.CodigoPostal, s.Direccion is { } d ? DireccionDto.De(d) : null, s.Activa);
}

internal static class ErroresDeSucursales
{
    public static ErrorNoEncontrado NoExiste() => new("La sucursal no existe.");

    public static ErrorDeConflicto Duplicada(string clave) => new($"Ya hay otra sucursal con la clave {clave}.");
}
