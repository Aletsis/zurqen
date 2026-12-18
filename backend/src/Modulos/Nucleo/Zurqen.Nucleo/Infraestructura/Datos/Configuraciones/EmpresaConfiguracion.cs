using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Empresas;

namespace Zurqen.Nucleo.Infraestructura.Datos.Configuraciones;

internal sealed class EmpresaConfiguracion : IEntityTypeConfiguration<Empresa>
{
    public void Configure(EntityTypeBuilder<Empresa> e)
    {
        e.ToTable("empresas");
        e.Property(x => x.Rfc).HasConversion(r => r.Valor, v => Rfc.Reconstituir(v)).HasMaxLength(Rfc.LongitudMaxima);
        e.Property(x => x.RazonSocial).HasMaxLength(300);
        e.Property(x => x.RegimenFiscal).HasMaxLength(3);
        e.Property(x => x.CodigoPostal).HasMaxLength(5).IsFixedLength();
        e.OwnsOne(x => x.Logotipo, l =>
        {
            l.Property(x => x.Archivo).HasMaxLength(100);
            l.Property(x => x.TipoDeContenido).HasMaxLength(20);
            l.Property(x => x.Bytes);
            l.Ignore(x => x.Version);
        });
        e.HasIndex(x => x.Rfc).IsUnique();
    }
}
