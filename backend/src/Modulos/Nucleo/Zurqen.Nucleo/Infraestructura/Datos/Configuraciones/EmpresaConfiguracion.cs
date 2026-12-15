using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Nucleo.Dominio.Empresas;

namespace Zurqen.Nucleo.Infraestructura.Datos.Configuraciones;

internal sealed class EmpresaConfiguracion : IEntityTypeConfiguration<Empresa>
{
    public void Configure(EntityTypeBuilder<Empresa> e)
    {
        e.ToTable("empresas");
        e.Property(x => x.Rfc).HasMaxLength(13);
        e.Property(x => x.RazonSocial).HasMaxLength(300);
        e.Property(x => x.RegimenFiscal).HasMaxLength(3);
        e.Property(x => x.CodigoPostal).HasMaxLength(5).IsFixedLength();
        e.HasIndex(x => x.Rfc).IsUnique();
    }
}
