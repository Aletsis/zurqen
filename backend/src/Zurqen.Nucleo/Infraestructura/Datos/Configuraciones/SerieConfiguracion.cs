using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Series;

namespace Zurqen.Nucleo.Infraestructura.Datos.Configuraciones;

internal sealed class SerieConfiguracion : IEntityTypeConfiguration<Serie>
{
    public void Configure(EntityTypeBuilder<Serie> e)
    {
        e.ToTable("series");
        e.Property(x => x.TipoDocumento).HasConversion<string>().HasMaxLength(20);
        e.Property(x => x.Prefijo)
            .HasConversion(p => p.Valor, v => Prefijo.Reconstituir(v))
            .HasMaxLength(Prefijo.LongitudMaxima);
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.EmpresaId, x.TipoDocumento, x.Prefijo }).IsUnique();
    }
}
