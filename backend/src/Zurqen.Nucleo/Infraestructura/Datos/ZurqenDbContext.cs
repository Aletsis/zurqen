using Microsoft.EntityFrameworkCore;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Series;

namespace Zurqen.Nucleo.Infraestructura.Datos;

/// <summary>
/// Contexto del Núcleo. El aislamiento por empresa y la asignación de empresa
/// los hacen los interceptores registrados en <see cref="ConfiguracionDatos.UsarZurqen"/>.
/// </summary>
public sealed class ZurqenDbContext(DbContextOptions<ZurqenDbContext> options) : DbContext(options)
{
    public DbSet<Empresa> Empresas => Set<Empresa>();

    public DbSet<Serie> Series => Set<Serie>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ZurqenDbContext).Assembly);
}
