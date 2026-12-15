using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Series;

namespace Zurqen.Nucleo.Infraestructura.Datos;

/// <summary>
/// Contexto del Núcleo, con sus tablas en el esquema <c>nucleo</c>. El aislamiento por empresa y la asignación
/// de empresa los hacen los interceptores registrados en <see cref="ConfiguracionDatos.UsarZurqen"/>.
/// </summary>
public sealed class NucleoDbContext(DbContextOptions<NucleoDbContext> options) : DbContext(options)
{
    public const string Esquema = "nucleo";

    public DbSet<Empresa> Empresas => Set<Empresa>();

    public DbSet<Serie> Series => Set<Serie>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Esquema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NucleoDbContext).Assembly);
    }
}
