namespace Zurqen.Compartido.Dominio;

/// <summary>
/// Una <see cref="Direccion"/> ya validada como se guarda en una entidad que tiene su código postal aparte porque lo lleva
/// el CFDI, y que puede existir sin el resto de la dirección (la empresa y sus sucursales).
/// </summary>
public sealed record DireccionSinCodigoPostal(
    string Calle, string NumeroExterior, string? NumeroInterior, string Colonia, string Municipio, string Estado)
{
    public static DireccionSinCodigoPostal De(Direccion d) =>
        new(d.Calle, d.NumeroExterior, d.NumeroInterior, d.Colonia, d.Municipio, d.Estado);

    public Direccion Con(string codigoPostal) =>
        Direccion.Reconstituir(Calle, NumeroExterior, NumeroInterior, Colonia, codigoPostal, Municipio, Estado);
}
