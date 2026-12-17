using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Fiscal.Dominio.Catalogos;

namespace Zurqen.Fiscal.Infraestructura.Datos.Configuraciones;

internal sealed class ClaveDeCatalogoConfiguracion : IEntityTypeConfiguration<ClaveDeCatalogo>
{
    public void Configure(EntityTypeBuilder<ClaveDeCatalogo> e)
    {
        e.ToTable("claves_de_catalogo");
        e.Property(x => x.Catalogo).HasConversion<string>().HasMaxLength(40);
        e.Property(x => x.Identidad).HasMaxLength(200);
        e.Property(x => x.Clave).HasMaxLength(40);
        e.Property(x => x.Atributos)
            .HasColumnType("jsonb")
            .HasConversion(
                d => JsonSerializer.Serialize(d, (JsonSerializerOptions?)null),
                json => JsonSerializer.Deserialize<Dictionary<string, string>>(json, (JsonSerializerOptions?)null)
                    ?? new Dictionary<string, string>(),
                new ValueComparer<Dictionary<string, string>>(
                    (a, b) => a!.Count == b!.Count && !a.Except(b).Any(),
                    d => d.Aggregate(0, (h, par) => HashCode.Combine(h, par.Key, par.Value)),
                    d => new Dictionary<string, string>(d)));

        e.HasIndex(x => new { x.Catalogo, x.Identidad }).IsUnique();
        e.HasIndex(x => new { x.Catalogo, x.Clave });

        // Búsqueda por cualquier parte de la clave o la descripción (LIKE '%…%'), en c_ClaveProdServ y c_CodigoPostal.
        e.HasIndex(x => x.Busqueda).HasMethod("gin").HasOperators("gin_trgm_ops");
    }
}
