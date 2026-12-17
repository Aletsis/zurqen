using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Modulos;

namespace Zurqen.Nucleo.Infraestructura.Datos.Configuraciones;

internal sealed class ModuloDeEmpresaConfiguracion : IEntityTypeConfiguration<ModuloDeEmpresa>
{
    public void Configure(EntityTypeBuilder<ModuloDeEmpresa> e)
    {
        e.ToTable("modulos_de_empresa");
        e.Property(x => x.Clave).HasMaxLength(40);
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.EmpresaId, x.Clave }).IsUnique();
    }
}
