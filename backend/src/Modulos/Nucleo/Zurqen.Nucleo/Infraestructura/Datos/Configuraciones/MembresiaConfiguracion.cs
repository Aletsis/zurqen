using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Infraestructura.Datos.Configuraciones;

internal sealed class MembresiaConfiguracion : IEntityTypeConfiguration<Membresia>
{
    public void Configure(EntityTypeBuilder<Membresia> e)
    {
        e.ToTable("membresias");
        e.Ignore(x => x.FuncionIds);
        e.Property(x => x.NumeroDeEmpleado)
            .HasConversion(n => n!.Valor, v => NumeroDeEmpleado.Reconstituir(v))
            .HasMaxLength(NumeroDeEmpleado.LongitudMaxima);
        e.HasMany(x => x.Funciones)
            .WithOne()
            .HasForeignKey(x => x.MembresiaId)
            .OnDelete(DeleteBehavior.Cascade);
        e.Navigation(x => x.Funciones).HasField("funciones").AutoInclude();
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.EmpresaId, x.UsuarioId }).IsUnique();
        e.HasIndex(x => x.UsuarioId);
        // Único en la empresa contando a las personas desactivadas (RF-NUC-11); varias personas pueden no tenerlo.
        e.HasIndex(x => new { x.EmpresaId, x.NumeroDeEmpleado }).IsUnique();
    }
}

internal sealed class FuncionDeMembresiaConfiguracion : IEntityTypeConfiguration<FuncionDeMembresia>
{
    public void Configure(EntityTypeBuilder<FuncionDeMembresia> e)
    {
        e.ToTable("funciones_de_membresia");
        // El id lo pone el dominio (UUID v7). Sin esto, EF trata una función nueva que se agrega a una membresía ya
        // guardada como si existiera, porque ya trae id, e intenta actualizarla en vez de insertarla.
        e.Property(x => x.Id).ValueGeneratedNever();
        // Compuesta con empresa_id: la base rechaza asignar una función de otra empresa aunque alguien conozca su id.
        e.HasOne<Funcion>()
            .WithMany()
            .HasForeignKey(x => new { x.EmpresaId, x.FuncionId })
            .HasPrincipalKey(f => new { f.EmpresaId, f.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.MembresiaId, x.FuncionId }).IsUnique();
    }
}
