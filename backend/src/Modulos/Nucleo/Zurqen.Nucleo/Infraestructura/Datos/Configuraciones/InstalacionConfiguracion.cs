using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Nucleo.Dominio.Instalacion;

namespace Zurqen.Nucleo.Infraestructura.Datos.Configuraciones;

/// <summary>
/// Tabla global de una fila, sin <c>empresa_id</c> ni RLS (RNF-SEG-06): la instalación no es de ninguna empresa. La
/// migración la protege de borrados y le da a zurqen_app solo SELECT, INSERT y UPDATE.
/// </summary>
internal sealed class InstalacionConfiguracion : IEntityTypeConfiguration<InstalacionGuardada>
{
    public void Configure(EntityTypeBuilder<InstalacionGuardada> e)
    {
        e.ToTable("instalacion", t =>
            t.HasCheckConstraint("ck_instalacion_una_sola_fila", $"id = {InstalacionGuardada.IdUnico}"));
        e.Property(x => x.Id).ValueGeneratedNever();
        e.Property(x => x.Modo).HasConversion<string>().HasMaxLength(20);
    }
}
