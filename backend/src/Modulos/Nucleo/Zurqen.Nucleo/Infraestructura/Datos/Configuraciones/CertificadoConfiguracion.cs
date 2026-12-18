using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Certificados;
using Zurqen.Nucleo.Dominio.Empresas;

namespace Zurqen.Nucleo.Infraestructura.Datos.Configuraciones;

internal sealed class CertificadoConfiguracion : IEntityTypeConfiguration<Certificado>
{
    public void Configure(EntityTypeBuilder<Certificado> e)
    {
        e.ToTable("certificados");
        e.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(10);
        e.Property(x => x.Numero).HasMaxLength(CertificadoDelSat.LongitudDelNumero).IsFixedLength();
        e.Property(x => x.Rfc).HasConversion(r => r.Valor, v => Rfc.Reconstituir(v)).HasMaxLength(Rfc.LongitudMaxima);
        e.OwnsOne(x => x.LlavePrivada);
        e.OwnsOne(x => x.Contrasena);
        e.Navigation(x => x.LlavePrivada).IsRequired();
        e.Navigation(x => x.Contrasena).IsRequired();
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        // Uno activo de cada tipo; los reemplazados se conservan.
        e.HasIndex(x => new { x.EmpresaId, x.Tipo }).IsUnique().HasFilter("activo");
    }
}
