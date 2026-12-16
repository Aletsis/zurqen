using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;

namespace Zurqen.Nucleo.Infraestructura.Datos.Configuraciones;

internal sealed class AjusteDePermisoConfiguracion : IEntityTypeConfiguration<AjusteDePermiso>
{
    public void Configure(EntityTypeBuilder<AjusteDePermiso> e)
    {
        e.ToTable("permisos_de_funcion");
        e.Property(x => x.Permiso).HasMaxLength(60);
        // Compuesta con empresa_id, como funciones_de_membresia; si la función se borra, sus ajustes se van con ella.
        e.HasOne<Funcion>()
            .WithMany()
            .HasForeignKey(x => new { x.EmpresaId, x.FuncionId })
            .HasPrincipalKey(f => new { f.EmpresaId, f.Id })
            .OnDelete(DeleteBehavior.Cascade);
        e.HasIndex(x => new { x.FuncionId, x.Permiso }).IsUnique();
    }
}
