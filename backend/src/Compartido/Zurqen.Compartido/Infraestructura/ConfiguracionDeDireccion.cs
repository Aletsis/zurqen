using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Infraestructura;

public static class ConfiguracionDeDireccion
{
    /// <summary>Las columnas <c>&lt;prefijo&gt;_calle</c>, <c>&lt;prefijo&gt;_colonia</c>…, con las longitudes de <see cref="Direccion"/>.</summary>
    public static void ConColumnas<T>(this OwnedNavigationBuilder<T, DireccionSinCodigoPostal> d, string prefijo)
        where T : class
    {
        d.Property(x => x.Calle).HasColumnName($"{prefijo}_calle").HasMaxLength(Direccion.LongitudMaximaDeCalle);
        d.Property(x => x.NumeroExterior)
            .HasColumnName($"{prefijo}_numero_exterior").HasMaxLength(Direccion.LongitudMaximaDeNumero);
        d.Property(x => x.NumeroInterior)
            .HasColumnName($"{prefijo}_numero_interior").HasMaxLength(Direccion.LongitudMaximaDeNumero);
        d.Property(x => x.Colonia).HasColumnName($"{prefijo}_colonia").HasMaxLength(Direccion.LongitudMaximaDeColonia);
        d.Property(x => x.Municipio)
            .HasColumnName($"{prefijo}_municipio").HasMaxLength(Direccion.LongitudMaximaDeMunicipio);
        d.Property(x => x.Estado).HasColumnName($"{prefijo}_estado").HasMaxLength(Direccion.LongitudMaximaDeEstado);
    }

    /// <summary>La regla de la tabla: la dirección va completa (el número interior es opcional) o no va.</summary>
    public static string CompletaONinguna(string prefijo) =>
        $"num_nulls({prefijo}_calle, {prefijo}_numero_exterior, {prefijo}_colonia, {prefijo}_municipio, {prefijo}_estado) "
        + $"IN (0, 5) AND ({prefijo}_calle IS NOT NULL OR {prefijo}_numero_interior IS NULL)";
}
