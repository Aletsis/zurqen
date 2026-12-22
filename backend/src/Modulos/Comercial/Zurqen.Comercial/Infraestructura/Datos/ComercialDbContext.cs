using Microsoft.EntityFrameworkCore;
using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Comercial.Dominio.Productos;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Infraestructura;

namespace Zurqen.Comercial.Infraestructura.Datos;

/// <summary>
/// Contexto de Comercial, con sus tablas en el esquema <c>comercial</c>. Todas llevan <c>empresa_id</c> y RLS. No tienen
/// llave foránea a <c>nucleo.empresas</c>: un módulo no usa las tablas de otro, y RLS solo deja escribir la empresa activa.
/// </summary>
public sealed class ComercialDbContext(
    DbContextOptions<ComercialDbContext> options, TransaccionCompartida? transaccion = null)
    : ContextoDeModulo(options, transaccion)
{
    public const string Esquema = "comercial";

    public DbSet<Cliente> Clientes => Set<Cliente>();

    public DbSet<Producto> Productos => Set<Producto>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Esquema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ComercialDbContext).Assembly);
    }

    /// <summary>Opciones comunes: las de todos los módulos (<see cref="ConfiguracionDatos.UsarZurqen"/>).</summary>
    public static DbContextOptions<ComercialDbContext> Opciones(string connectionString, IEmpresaActual empresaActual)
    {
        var builder = new DbContextOptionsBuilder<ComercialDbContext>();
        builder.UsarZurqen(connectionString, empresaActual, Esquema);
        return builder.Options;
    }
}
