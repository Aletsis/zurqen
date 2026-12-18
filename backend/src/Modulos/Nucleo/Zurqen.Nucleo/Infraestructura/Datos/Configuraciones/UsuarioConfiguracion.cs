using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Compartido.Dominio;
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
        e.Property(x => x.Nombre).HasMaxLength(NombreDePersona.LongitudMaximaDelNombre);
        e.Property(x => x.ApellidoPaterno).HasMaxLength(NombreDePersona.LongitudMaximaDelApellido);
        e.Property(x => x.ApellidoMaterno).HasMaxLength(NombreDePersona.LongitudMaximaDelApellido);
        e.Ignore(x => x.NombreCompleto);
        e.Property(x => x.SelloDeSeguridad).HasMaxLength(64);
        // Cifrados con Data Protection (la clave) y con SHA-256 (los códigos): la base nunca los tiene en claro.
        e.Property(x => x.ClaveDelAutenticador);
        e.PrimitiveCollection(x => x.CodigosDeRecuperacion)
            .HasField("codigosDeRecuperacion")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        e.HasIndex(x => x.Correo).IsUnique();
    }
}
