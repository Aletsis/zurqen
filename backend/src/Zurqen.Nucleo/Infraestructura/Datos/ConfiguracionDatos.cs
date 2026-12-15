using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Zurqen.Nucleo.Aplicacion.Multiempresa;
using Zurqen.Nucleo.Infraestructura.Multiempresa;

namespace Zurqen.Nucleo.Infraestructura.Datos;

public static class ConfiguracionDatos
{
    /// <summary>Opciones comunes de EF Core para ZURQEN: PostgreSQL, snake_case e interceptores multiempresa.</summary>
    public static DbContextOptionsBuilder UsarZurqen(
        this DbContextOptionsBuilder options,
        string connectionString,
        IEmpresaActual empresaActual) =>
        options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migraciones"))
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(
                new EmpresaRlsInterceptor(empresaActual),
                new AsignarEmpresaInterceptor(empresaActual));
}

/// <summary>Usada por <c>dotnet ef</c>. Las migraciones corren con el rol dueño (zurqen_owner).</summary>
public sealed class ZurqenDbContextFactory : IDesignTimeDbContextFactory<ZurqenDbContext>
{
    public ZurqenDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("ZURQEN_MIGRACIONES_CS")
            ?? "Host=localhost;Database=zurqen;Username=zurqen_owner;Password=zurqen_owner_dev";
        var builder = new DbContextOptionsBuilder<ZurqenDbContext>();
        builder.UsarZurqen(cs, new EmpresaActual());
        return new ZurqenDbContext(builder.Options);
    }
}
