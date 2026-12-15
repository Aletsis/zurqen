using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Infraestructura.Datos.Configuraciones;

internal sealed class MembresiaConfiguracion : IEntityTypeConfiguration<Membresia>
{
    public void Configure(EntityTypeBuilder<Membresia> e)
    {
        e.ToTable("membresias");
        // text[] con los nombres de las funciones: legible en SQL y estable si cambia el orden del enum.
        e.PrimitiveCollection(x => x.Funciones)
            .HasField("funciones")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .ElementType(t => t.HasConversion<string>());
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.EmpresaId, x.UsuarioId }).IsUnique();
        e.HasIndex(x => x.UsuarioId);
    }
}
