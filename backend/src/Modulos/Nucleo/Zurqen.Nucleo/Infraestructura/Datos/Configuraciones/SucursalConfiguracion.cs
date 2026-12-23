using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Sucursales;

namespace Zurqen.Nucleo.Infraestructura.Datos.Configuraciones;

internal sealed class SucursalConfiguracion : IEntityTypeConfiguration<Sucursal>
{
    public void Configure(EntityTypeBuilder<Sucursal> e)
    {
        // RF-NUC-14: la dirección va completa o no va (la "Matriz" recién creada y las sucursales de antes de pedirla).
        e.ToTable("sucursales", t => t.HasCheckConstraint(
            "ck_sucursales_direccion_completa", ConfiguracionDeDireccion.CompletaONinguna("direccion")));
        e.Ignore(x => x.Direccion);
        e.OwnsOne(x => x.RestoDeLaDireccion, d => d.ConColumnas("direccion"));
        e.Property(x => x.Clave).HasMaxLength(DatosDeSucursal.LongitudMaximaDeClave);
        e.Property(x => x.Nombre).HasMaxLength(DatosDeSucursal.LongitudMaximaDeNombre);
        e.Property(x => x.CodigoPostal).HasMaxLength(5).IsFixedLength();
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        // Destino de la llave foránea compuesta de series: la sucursal debe ser de la misma empresa.
        e.HasAlternateKey(x => new { x.EmpresaId, x.Id });
        e.HasIndex(x => new { x.EmpresaId, x.Clave }).IsUnique();
    }
}
