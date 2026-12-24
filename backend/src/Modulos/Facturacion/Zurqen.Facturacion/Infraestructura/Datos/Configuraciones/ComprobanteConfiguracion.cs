using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;

namespace Zurqen.Facturacion.Infraestructura.Datos.Configuraciones;

internal sealed class ComprobanteConfiguracion : IEntityTypeConfiguration<Comprobante>
{
    public void Configure(EntityTypeBuilder<Comprobante> e)
    {
        // O lo selló ZURQEN, o lleva lo que se le manda a un PAC que sella.
        e.ToTable("comprobantes", t => t.HasCheckConstraint(
            "ck_comprobantes_quien_sella", "(numero_de_certificado IS NULL) = (solicitud IS NOT NULL)"));
        e.Property(x => x.NumeroDeCertificado).HasMaxLength(20).IsFixedLength();
        e.Property(x => x.Logotipo).HasMaxLength(200);
        // Con uno, la factura ya no se puede borrar. Lleva varios si se corrigió.
        e.HasOne<Factura>().WithMany().HasForeignKey(x => x.FacturaId).OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.FacturaId, x.Numero }).IsUnique();
    }
}

internal sealed class TimbreConfiguracion : IEntityTypeConfiguration<Timbre>
{
    public void Configure(EntityTypeBuilder<Timbre> e)
    {
        e.ToTable("timbres");
        e.Property(x => x.Fecha).HasColumnType("timestamp without time zone");
        e.Property(x => x.RfcDelPac).HasMaxLength(13);
        e.Property(x => x.SelloDelSat).HasMaxLength(2000);
        e.Property(x => x.NumeroDeCertificadoDelSat).HasMaxLength(20).IsFixedLength();
        // Uno por factura, pase lo que pase (RF-FAC-04), y un folio fiscal no se repite.
        e.HasOne<Factura>().WithOne().HasForeignKey<Timbre>(x => x.FacturaId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Comprobante>().WithOne().HasForeignKey<Timbre>(x => x.ComprobanteId).OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.EmpresaId, x.Uuid }).IsUnique();
    }
}
