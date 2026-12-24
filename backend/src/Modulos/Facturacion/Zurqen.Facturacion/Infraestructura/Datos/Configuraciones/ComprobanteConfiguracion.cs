using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;

namespace Zurqen.Facturacion.Infraestructura.Datos.Configuraciones;

internal sealed class ComprobanteConfiguracion : IEntityTypeConfiguration<Comprobante>
{
    public void Configure(EntityTypeBuilder<Comprobante> e)
    {
        e.ToTable("comprobantes");
        e.Property(x => x.NumeroDeCertificado).HasMaxLength(20).IsFixedLength();
        // Uno por factura, que con él ya no se puede borrar.
        e.HasOne<Factura>().WithOne().HasForeignKey<Comprobante>(x => x.FacturaId).OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.EmpresaId, x.FacturaId });
    }
}
