using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Dominio.Empresas;

namespace Zurqen.Nucleo.Infraestructura.Datos.Configuraciones;

internal sealed class EmpresaConfiguracion : IEntityTypeConfiguration<Empresa>
{
    public void Configure(EntityTypeBuilder<Empresa> e)
    {
        // RF-NUC-06: el domicilio fiscal va completo o no va (empresas de antes de pedirlo).
        e.ToTable("empresas", t => t.HasCheckConstraint(
            "ck_empresas_domicilio_completo", ConfiguracionDeDireccion.CompletaONinguna("domicilio")));
        e.Ignore(x => x.Domicilio);
        e.OwnsOne(x => x.RestoDelDomicilio, d => d.ConColumnas("domicilio"));
        e.Property(x => x.Rfc).HasConversion(r => r.Valor, v => Rfc.Reconstituir(v)).HasMaxLength(Rfc.LongitudMaxima);
        e.Property(x => x.RazonSocial).HasMaxLength(300);
        e.Property(x => x.RegimenFiscal).HasMaxLength(3);
        e.Property(x => x.CodigoPostal).HasMaxLength(5).IsFixedLength();
        e.Property(x => x.EstimuloFronterizo).HasConversion<string>().HasMaxLength(10).HasDefaultValue(EstimuloFronterizo.Ninguno);
        e.OwnsOne(x => x.Logotipo, l =>
        {
            l.Property(x => x.Archivo).HasMaxLength(100);
            l.Property(x => x.TipoDeContenido).HasMaxLength(20);
            l.Property(x => x.Bytes);
            l.Ignore(x => x.Version);
        });
        e.HasIndex(x => x.Rfc).IsUnique();
    }
}
