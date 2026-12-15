using Microsoft.EntityFrameworkCore;
using Zurqen.Nucleo.Empresas;
using Zurqen.Nucleo.Multiempresa;
using Zurqen.Nucleo.Series;

namespace Zurqen.Nucleo.Datos;

public sealed class ZurqenDbContext(DbContextOptions<ZurqenDbContext> options, IEmpresaActual empresaActual)
    : DbContext(options)
{
    public DbSet<Empresa> Empresas => Set<Empresa>();

    public DbSet<Serie> Series => Set<Serie>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Empresa>(e =>
        {
            e.ToTable("empresas");
            e.Property(x => x.Rfc).HasMaxLength(13);
            e.Property(x => x.RazonSocial).HasMaxLength(300);
            e.Property(x => x.RegimenFiscal).HasMaxLength(3);
            e.Property(x => x.CodigoPostal).HasMaxLength(5).IsFixedLength();
            e.HasIndex(x => x.Rfc).IsUnique();
        });

        b.Entity<Serie>(e =>
        {
            e.ToTable("series");
            e.Property(x => x.TipoDocumento).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Prefijo).HasMaxLength(25);
            e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.EmpresaId, x.TipoDocumento, x.Prefijo }).IsUnique();
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AsignarEmpresa();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        AsignarEmpresa();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>Las entidades nuevas toman la empresa activa; RLS rechaza cualquier otra.</summary>
    private void AsignarEmpresa()
    {
        foreach (var entry in ChangeTracker.Entries<IEntidadDeEmpresa>())
        {
            if (entry.State != EntityState.Added || entry.Entity.EmpresaId != Guid.Empty)
            {
                continue;
            }

            entry.Entity.EmpresaId = empresaActual.EmpresaId
                ?? throw new InvalidOperationException("No hay empresa activa para guardar datos de empresa.");
        }
    }
}
