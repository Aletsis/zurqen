using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Fiscal.Dominio.Catalogos;

namespace Zurqen.Fiscal.Infraestructura.Datos;

/// <summary>
/// Contexto de Fiscal, con sus tablas en el esquema <c>fiscal</c>. Los catálogos del SAT son globales (S2, D3): no
/// llevan <c>empresa_id</c> ni RLS, <c>zurqen_app</c> solo los lee y solo <c>zurqen_catalogos</c> los escribe.
/// </summary>
public sealed class FiscalDbContext(
    DbContextOptions<FiscalDbContext> options, TransaccionCompartida? transaccion = null)
    : ContextoDeModulo(options, transaccion)
{
    public const string Esquema = "fiscal";

    public DbSet<ClaveDeCatalogo> Claves => Set<ClaveDeCatalogo>();

    public DbSet<ImportacionDeCatalogo> Importaciones => Set<ImportacionDeCatalogo>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Esquema);
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FiscalDbContext).Assembly);
    }

    /// <summary>Opciones comunes: las de todos los módulos (<see cref="ConfiguracionDatos.UsarZurqen"/>).</summary>
    public static DbContextOptions<FiscalDbContext> Opciones(string connectionString)
    {
        var builder = new DbContextOptionsBuilder<FiscalDbContext>();
        builder.UsarZurqen(connectionString, new EmpresaActual(), Esquema);
        return builder.Options;
    }
}
