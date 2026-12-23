using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Aplicacion;

/// <summary>Una dirección en México, como la regresan los módulos.</summary>
/// <param name="Estado">Sale del código postal.</param>
/// <param name="Municipio">El municipio o la alcaldía.</param>
public sealed record DireccionDto(
    string Calle,
    string NumeroExterior,
    string? NumeroInterior,
    string Colonia,
    string CodigoPostal,
    string Municipio,
    string Estado)
{
    public static DireccionDto De(Direccion d) =>
        new(d.Calle, d.NumeroExterior, d.NumeroInterior, d.Colonia, d.CodigoPostal, d.Municipio, d.Estado);
}
