using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Facturacion.Dominio.Pac;

namespace Zurqen.Facturacion.Infraestructura.Datos.Configuraciones;

internal sealed class CuentaDePacConfiguracion : IEntityTypeConfiguration<CuentaDePac>
{
    public void Configure(EntityTypeBuilder<CuentaDePac> e)
    {
        // RF-FAC-10: la activa siempre puede timbrar, y solo entra con usuario la que lo tiene.
        e.ToTable("cuentas_de_pac", t =>
        {
            t.HasCheckConstraint("ck_cuentas_de_pac_activa_con_secreto", "NOT activa OR secreto_sobre IS NOT NULL");
            t.HasCheckConstraint("ck_cuentas_de_pac_usuario", "(usuario IS NOT NULL) = (acceso = 'UsuarioYContrasena')");
            t.HasCheckConstraint("ck_cuentas_de_pac_pausa", "num_nulls(motivo_de_pausa, pausada_en) IN (0, 2)");
        });
        e.Property(x => x.Proveedor).HasMaxLength(20);
        e.Property(x => x.Ambiente).HasConversion<string>().HasMaxLength(20);
        e.Property(x => x.Acceso).HasConversion<string>().HasMaxLength(20);
        e.Property(x => x.Usuario).HasMaxLength(CuentaDePac.LongitudMaximaDelUsuario);
        e.Property(x => x.MotivoDePausa).HasMaxLength(CuentaDePac.LongitudMaximaDelMotivo);
        e.OwnsOne(x => x.Secreto);
        // Una activa por empresa.
        e.HasIndex(x => x.EmpresaId).IsUnique().HasFilter("activa");
    }
}
