using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Infraestructura.Datos.Configuraciones;

internal sealed class UsuarioConfiguracion : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> e)
    {
        e.ToTable("usuarios");
        e.Property(x => x.Correo)
            .HasConversion(c => c.Valor, v => CorreoElectronico.Reconstituir(v))
            .HasMaxLength(CorreoElectronico.LongitudMaxima);
        e.Property(x => x.Nombre).HasMaxLength(Usuario.LongitudMaximaDelNombre);
        e.Property(x => x.SelloDeSeguridad).HasMaxLength(64);
        e.HasIndex(x => x.Correo).IsUnique();
    }
}
