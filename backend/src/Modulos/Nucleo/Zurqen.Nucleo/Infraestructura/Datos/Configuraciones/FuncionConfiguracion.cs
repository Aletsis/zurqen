using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Funciones;

namespace Zurqen.Nucleo.Infraestructura.Datos.Configuraciones;

internal sealed class FuncionConfiguracion : IEntityTypeConfiguration<Funcion>
{
    public void Configure(EntityTypeBuilder<Funcion> e)
    {
        e.ToTable("funciones");
        e.Property(x => x.Nombre).HasMaxLength(Funcion.LargoMaximoDelNombre);
        e.Property(x => x.Plantilla).HasConversion<string>().HasMaxLength(20);
        e.Ignore(x => x.EsDireccion);
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        // Destino de la llave foránea compuesta de funciones_de_membresia: la función debe ser de la misma empresa.
        e.HasAlternateKey(x => new { x.EmpresaId, x.Id });
        e.HasIndex(x => new { x.EmpresaId, x.Nombre }).IsUnique();
        // Una sola función de sistema (plantilla Dirección) por empresa: a ella se amarran los candados.
        e.HasIndex(x => x.EmpresaId)
            .IsUnique()
            .HasFilter("plantilla = 'Direccion'")
            .HasDatabaseName("ix_funciones_empresa_id_direccion");
    }
}
