using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Dominio.Textos;

namespace Zurqen.Facturacion.Infraestructura.Datos;

/// <summary>
/// Contexto de Facturación, con sus tablas en el esquema <c>facturacion</c>. Todas llevan <c>empresa_id</c> y RLS. No tienen
/// llave foránea a <c>nucleo.empresas</c>: un módulo no usa las tablas de otro, y RLS solo deja escribir la empresa activa.
/// </summary>
public sealed class FacturacionDbContext(
    DbContextOptions<FacturacionDbContext> options, TransaccionCompartida? transaccion = null)
    : ContextoDeModulo(options, transaccion)
{
    public const string Esquema = "facturacion";

    public DbSet<Factura> Facturas => Set<Factura>();

    public DbSet<VentaApartada> VentasApartadas => Set<VentaApartada>();

    public DbSet<Comprobante> Comprobantes => Set<Comprobante>();

    public DbSet<Timbre> Timbres => Set<Timbre>();

    public DbSet<CuentaDePac> CuentasDePac => Set<CuentaDePac>();

    public DbSet<TextosDelPdf> TextosDelPdf => Set<TextosDelPdf>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Esquema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FacturacionDbContext).Assembly);
    }

    /// <summary>Opciones comunes: las de todos los módulos (<see cref="ConfiguracionDatos.UsarZurqen"/>).</summary>
    public static DbContextOptions<FacturacionDbContext> Opciones(string connectionString, IEmpresaActual empresaActual)
    {
        var builder = new DbContextOptionsBuilder<FacturacionDbContext>();
        builder.UsarZurqen(connectionString, empresaActual, Esquema);
        return builder.Options;
    }
}
