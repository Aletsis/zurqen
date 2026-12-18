using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Certificados;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Instalacion;
using Zurqen.Nucleo.Dominio.Modulos;
using Zurqen.Nucleo.Dominio.Permisos;
using Zurqen.Nucleo.Dominio.Series;
using Zurqen.Nucleo.Dominio.Sucursales;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Infraestructura.Datos;

/// <summary>
/// Contexto del Núcleo, con sus tablas en el esquema <c>nucleo</c>. El aislamiento por empresa y la asignación
/// de empresa los hacen los interceptores registrados en <see cref="ConfiguracionDatos.UsarZurqen"/>.
/// </summary>
public sealed class NucleoDbContext(
    DbContextOptions<NucleoDbContext> options, TransaccionCompartida? transaccion = null)
    : ContextoDeModulo(options, transaccion)
{
    public const string Esquema = "nucleo";

    public DbSet<Empresa> Empresas => Set<Empresa>();

    public DbSet<Sucursal> Sucursales => Set<Sucursal>();

    public DbSet<Certificado> Certificados => Set<Certificado>();

    public DbSet<Serie> Series => Set<Serie>();

    public DbSet<Usuario> Usuarios => Set<Usuario>();

    public DbSet<Funcion> Funciones => Set<Funcion>();

    public DbSet<Membresia> Membresias => Set<Membresia>();

    public DbSet<FuncionDeMembresia> FuncionesDeMembresia => Set<FuncionDeMembresia>();

    public DbSet<AjusteDePermiso> PermisosDeFuncion => Set<AjusteDePermiso>();

    public DbSet<ModuloDeEmpresa> ModulosDeEmpresa => Set<ModuloDeEmpresa>();

    public DbSet<RegistroDeBitacora> Bitacora => Set<RegistroDeBitacora>();

    /// <summary>Global, de una sola fila (RNF-SEG-06).</summary>
    public DbSet<InstalacionGuardada> Instalacion => Set<InstalacionGuardada>();

    /// <summary>
    /// Bloquea la fila de la empresa activa hasta guardar (o hasta liberar el contexto), para las reglas que dependen de
    /// varias filas: módulos con sus dependencias, al menos una sucursal activa, un certificado activo por tipo. Lee esas filas después de llamarlo.
    /// No estorba a quien inserta filas de la empresa (<c>FOR NO KEY UPDATE</c>), como un documento que además tomó un folio.
    /// </summary>
    internal async Task BloquearEmpresaAsync(CancellationToken ct)
    {
        await Transaccion.IniciarAsync(ct);
        await Database.ExecuteSqlAsync(
            $"SELECT 1 FROM nucleo.empresas WHERE id = public.app_empresa_actual() FOR NO KEY UPDATE", ct);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Esquema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NucleoDbContext).Assembly);
    }
}
