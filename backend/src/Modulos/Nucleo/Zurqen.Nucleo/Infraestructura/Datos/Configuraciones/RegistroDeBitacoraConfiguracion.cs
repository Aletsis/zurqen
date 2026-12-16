using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Infraestructura.Datos.Configuraciones;

internal sealed class RegistroDeBitacoraConfiguracion : IEntityTypeConfiguration<RegistroDeBitacora>
{
    public void Configure(EntityTypeBuilder<RegistroDeBitacora> e)
    {
        e.ToTable("bitacora");
        e.Property(x => x.Origen).HasConversion<string>().HasMaxLength(20);
        e.Property(x => x.Accion).HasMaxLength(RegistroDeBitacora.LongitudMaxima);
        e.Property(x => x.Entidad).HasMaxLength(RegistroDeBitacora.LongitudMaxima);
        e.Property(x => x.Antes).HasColumnType("jsonb");
        e.Property(x => x.Despues).HasColumnType("jsonb");
        e.Property(x => x.Ip).HasColumnType("inet");
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        // La consulta filtra por empresa (RLS) y pagina por id, del más reciente al más antiguo.
        e.HasIndex(x => new { x.EmpresaId, x.Id });
        e.HasIndex(x => new { x.EmpresaId, x.UsuarioId });
        e.HasIndex(x => new { x.EmpresaId, x.Accion });
    }
}
