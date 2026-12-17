using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Fiscal.Dominio.Catalogos;

namespace Zurqen.Fiscal.Infraestructura.Datos.Configuraciones;

internal sealed class ImportacionDeCatalogoConfiguracion : IEntityTypeConfiguration<ImportacionDeCatalogo>
{
    public void Configure(EntityTypeBuilder<ImportacionDeCatalogo> e)
    {
        e.ToTable("importaciones_de_catalogo");
        e.Property(x => x.Catalogo).HasConversion<string>().HasMaxLength(40);
        e.Property(x => x.Version).HasMaxLength(20);
        e.Property(x => x.Revision).HasMaxLength(20);
        e.Property(x => x.Archivo).HasMaxLength(260);
        e.HasIndex(x => new { x.Catalogo, x.CreadoEn });
    }
}
