using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Comercial.Dominio.Productos;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Comercial.Infraestructura.Datos.Configuraciones;

internal sealed class ProductoConfiguracion : IEntityTypeConfiguration<Producto>
{
    public void Configure(EntityTypeBuilder<Producto> e)
    {
        // RF-COM-03: el precio es mayor que cero, y lleva IVA solo si es objeto de impuesto (02).
        e.ToTable("productos", t =>
        {
            t.HasCheckConstraint("ck_productos_precio_positivo", "precio_unitario > 0");
            t.HasCheckConstraint("ck_productos_iva_segun_objeto", "(objeto_imp = '02') = (iva IS NOT NULL)");
            // RF-FIS-03: sin IVA que trasladar no hay qué retener.
            t.HasCheckConstraint(
                "ck_productos_retencion_con_iva", "retencion_de_iva = 'Ninguna' OR coalesce(iva IN ('Tasa16', 'Tasa8'), false)");
        });
        e.Ignore(x => x.Impuestos);
        e.Property(x => x.Descripcion).HasMaxLength(DatosDeProducto.LongitudMaximaDeDescripcion);
        e.Property(x => x.NumeroIdentificacion).HasMaxLength(DatosDeProducto.LongitudMaximaDeNumeroIdentificacion);
        e.Property(x => x.ClaveProdServ).HasMaxLength(DatosDeProducto.LongitudDeClaveProdServ).IsFixedLength();
        e.Property(x => x.ClaveUnidad).HasMaxLength(DatosDeProducto.LongitudMaximaDeClaveUnidad);
        e.Property(x => x.PrecioUnitario).HasPrecision(
            PrecioDeProducto.Enteros + PrecioDeProducto.Decimales, PrecioDeProducto.Decimales);
        e.Property(x => x.ObjetoImp).HasMaxLength(2).IsFixedLength();
        e.Property(x => x.Iva).HasConversion<string>().HasMaxLength(10);
        e.Property(x => x.RetencionDeIva).HasConversion<string>().HasMaxLength(20).HasDefaultValue(RetencionDeIva.Ninguna);

        // El listado: por empresa (RLS) y en orden de alta.
        e.HasIndex(x => new { x.EmpresaId, x.Id });
    }
}
