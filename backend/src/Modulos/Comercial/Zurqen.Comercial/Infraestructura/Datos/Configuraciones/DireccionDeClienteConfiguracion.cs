using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Infraestructura.Datos.Configuraciones;

internal sealed class DireccionDeClienteConfiguracion : IEntityTypeConfiguration<DireccionDeCliente>
{
    public void Configure(EntityTypeBuilder<DireccionDeCliente> e)
    {
        // RF-COM-07: al menos un uso.
        e.ToTable("direcciones_de_cliente", t => t.HasCheckConstraint(
            "ck_direcciones_de_cliente_con_uso", "para_entrega OR para_servicio"));
        e.Ignore(x => x.Direccion);
        e.Property(x => x.Nombre).HasMaxLength(DatosDeDireccionDeCliente.LongitudMaximaDeNombre);
        e.Property(x => x.Calle).HasMaxLength(Direccion.LongitudMaximaDeCalle);
        e.Property(x => x.NumeroExterior).HasMaxLength(Direccion.LongitudMaximaDeNumero);
        e.Property(x => x.NumeroInterior).HasMaxLength(Direccion.LongitudMaximaDeNumero);
        e.Property(x => x.Colonia).HasMaxLength(Direccion.LongitudMaximaDeColonia);
        e.Property(x => x.CodigoPostal).HasMaxLength(5).IsFixedLength();
        e.Property(x => x.Municipio).HasMaxLength(Direccion.LongitudMaximaDeMunicipio);
        e.Property(x => x.Estado).HasMaxLength(Direccion.LongitudMaximaDeEstado);
        e.Property(x => x.Referencias).HasMaxLength(DatosDeDireccionDeCliente.LongitudMaximaDeReferencias);
        e.Property(x => x.Recibe).HasMaxLength(DatosDeDireccionDeCliente.LongitudMaximaDeRecibe);
        e.Property(x => x.Telefono).HasMaxLength(ReglasDeTelefono.Digitos).IsFixedLength();

        // Las de un cliente, por empresa (RLS) y en orden de alta.
        e.HasIndex(x => new { x.EmpresaId, x.ClienteId, x.Id });
    }
}
