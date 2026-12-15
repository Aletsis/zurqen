using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Zurqen.Nucleo.Multiempresa;

namespace Zurqen.Nucleo.Datos;

public static class ConfiguracionDatos
{
    /// <summary>Opciones comunes de EF Core para ZURQEN: PostgreSQL, snake_case y el interceptor de RLS.</summary>
    public static DbContextOptionsBuilder UsarZurqen(
        this DbContextOptionsBuilder options,
        string connectionString,
        IEmpresaActual empresaActual) =>
        options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migraciones"))
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(new EmpresaRlsInterceptor(empresaActual));
}

/// <summary>Usada por <c>dotnet ef</c>. Las migraciones corren con el rol dueño (zurqen_owner).</summary>
public sealed class ZurqenDbContextFactory : IDesignTimeDbContextFactory<ZurqenDbContext>
{
    public ZurqenDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("ZURQEN_MIGRACIONES_CS")
            ?? "Host=localhost;Database=zurqen;Username=zurqen_owner;Password=zurqen_owner_dev";
        var empresa = new EmpresaActual();
        var builder = new DbContextOptionsBuilder<ZurqenDbContext>();
        builder.UsarZurqen(cs, empresa);
        return new ZurqenDbContext(builder.Options, empresa);
    }
}
