using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Infraestructura.Datos.Configuraciones;

internal sealed class ClienteConfiguracion : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> e)
    {
        // RF-COM-01: los datos fiscales van todos o ninguno, y el domicilio fiscal completo, solo con ellos.
        e.ToTable("clientes", t =>
        {
            t.HasCheckConstraint(
                "ck_clientes_datos_fiscales_completos",
                "num_nulls(rfc, nombre_fiscal, regimen_fiscal, codigo_postal, uso_cfdi) IN (0, 5)");
            t.HasCheckConstraint(
                "ck_clientes_domicilio_fiscal_completo",
                "num_nulls(domicilio_calle, domicilio_numero_exterior, domicilio_colonia, domicilio_municipio, "
                + "domicilio_estado) IN (0, 5) AND (domicilio_calle IS NULL OR rfc IS NOT NULL) "
                + "AND (domicilio_calle IS NOT NULL OR domicilio_numero_interior IS NULL)");
        });
        e.Ignore(x => x.Fiscales);
        e.Property(x => x.Nombre).HasMaxLength(DatosDeCliente.LongitudMaximaDeNombre);
        e.Property(x => x.Rfc).HasConversion(r => r!.Valor, v => Rfc.Reconstituir(v)).HasMaxLength(Rfc.LongitudMaxima);
        e.Property(x => x.NombreFiscal).HasMaxLength(DatosFiscales.LongitudMaximaDeNombre);
        e.Property(x => x.RegimenFiscal).HasMaxLength(3).IsFixedLength();
        e.Property(x => x.CodigoPostal).HasMaxLength(5).IsFixedLength();
        e.Property(x => x.UsoCfdi).HasMaxLength(4);
        e.Property(x => x.Correo)
            .HasConversion(c => c!.Valor, v => CorreoElectronico.Reconstituir(v))
            .HasMaxLength(CorreoElectronico.LongitudMaxima);
        e.Property(x => x.Telefono).HasMaxLength(ReglasDeTelefono.Digitos).IsFixedLength();
        e.Property(x => x.DomicilioCalle).HasMaxLength(Direccion.LongitudMaximaDeCalle);
        e.Property(x => x.DomicilioNumeroExterior).HasMaxLength(Direccion.LongitudMaximaDeNumero);
        e.Property(x => x.DomicilioNumeroInterior).HasMaxLength(Direccion.LongitudMaximaDeNumero);
        e.Property(x => x.DomicilioColonia).HasMaxLength(Direccion.LongitudMaximaDeColonia);
        e.Property(x => x.DomicilioMunicipio).HasMaxLength(Direccion.LongitudMaximaDeMunicipio);
        e.Property(x => x.DomicilioEstado).HasMaxLength(Direccion.LongitudMaximaDeEstado);

        // RF-COM-07: sin llave foránea a la predeterminada, para no tener un ciclo con direcciones_de_cliente; el dominio
        // la mantiene entre las activas.
        e.HasMany(x => x.Direcciones).WithOne().HasForeignKey(d => d.ClienteId).OnDelete(DeleteBehavior.Restrict);
        e.Navigation(x => x.Direcciones).HasField("direcciones");
        e.Ignore(x => x.DireccionesActivas);

        // RF-COM-02: el RFC no se repite entre los clientes activos de la empresa; el de uno dado de baja queda libre. Puede
        // haber varios sin RFC.
        e.HasIndex(x => new { x.EmpresaId, x.Rfc }).IsUnique().HasFilter("activo");
        // El listado: por empresa (RLS) y en orden de alta.
        e.HasIndex(x => new { x.EmpresaId, x.Id });
    }
}
