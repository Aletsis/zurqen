using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Series;
using Zurqen.Nucleo.Dominio.Sucursales;

namespace Zurqen.Nucleo.Infraestructura.Datos.Configuraciones;

internal sealed class SerieConfiguracion : IEntityTypeConfiguration<Serie>
{
    public void Configure(EntityTypeBuilder<Serie> e)
    {
        e.ToTable("series", t =>
        {
            t.HasCheckConstraint("ck_series_siguiente_folio", "siguiente_folio >= 1");
            t.HasCheckConstraint("ck_series_predeterminada_activa", "activa OR NOT predeterminada");
        });
        e.Ignore(x => x.TieneFolios);
        e.Property(x => x.TipoDocumento).HasConversion<string>().HasMaxLength(20);
        e.Property(x => x.Prefijo)
            .HasConversion(p => p.Valor, v => Prefijo.Reconstituir(v))
            .HasMaxLength(Prefijo.LongitudMaxima);
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        // Compuesta con empresa_id: la base rechaza una serie en la sucursal de otra empresa aunque alguien conozca su id.
        e.HasOne<Sucursal>()
            .WithMany()
            .HasForeignKey(x => new { x.EmpresaId, x.SucursalId })
            .HasPrincipalKey(s => new { s.EmpresaId, s.Id })
            .OnDelete(DeleteBehavior.Restrict);
        // Una predeterminada por tipo de documento en cada sucursal.
        e.HasIndex(x => new { x.SucursalId, x.TipoDocumento }).IsUnique().HasFilter("predeterminada");
        e.HasIndex(x => new { x.EmpresaId, x.TipoDocumento, x.Prefijo }).IsUnique();
    }
}
