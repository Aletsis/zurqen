using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Sucursales;

namespace Zurqen.Nucleo.Infraestructura.Datos.Configuraciones;

internal sealed class SucursalConfiguracion : IEntityTypeConfiguration<Sucursal>
{
    public void Configure(EntityTypeBuilder<Sucursal> e)
    {
        e.ToTable("sucursales");
        e.Property(x => x.Clave).HasMaxLength(DatosDeSucursal.LongitudMaximaDeClave);
        e.Property(x => x.Nombre).HasMaxLength(DatosDeSucursal.LongitudMaximaDeNombre);
        e.Property(x => x.CodigoPostal).HasMaxLength(5).IsFixedLength();
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.EmpresaId, x.Clave }).IsUnique();
    }
}
