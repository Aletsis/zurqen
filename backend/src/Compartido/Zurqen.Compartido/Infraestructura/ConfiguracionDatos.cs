using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Zurqen.Compartido.Aplicacion;

namespace Zurqen.Compartido.Infraestructura;

public static class ConfiguracionDatos
{
    /// <summary>Nombre de la tabla de historial de migraciones; cada módulo la tiene en su propio esquema.</summary>
    public const string TablaDeMigraciones = "__ef_migraciones";

    /// <summary>
    /// Opciones comunes de EF Core para el DbContext de un módulo: PostgreSQL, snake_case, historial de
    /// migraciones en el esquema del módulo e interceptores multiempresa.
    /// </summary>
    public static DbContextOptionsBuilder UsarZurqen(
        this DbContextOptionsBuilder options,
        string connectionString,
        IEmpresaActual empresaActual,
        string esquema,
        IUsuarioActual? usuarioActual = null) =>
        options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(TablaDeMigraciones, esquema))
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(
                new EmpresaRlsInterceptor(empresaActual, usuarioActual),
                new AsignarEmpresaInterceptor(empresaActual));

    /// <summary>
    /// Servicios multiempresa que comparten todos los módulos: la empresa activa y el usuario actual, con alcance
    /// por petición.
    /// Cada módulo puede llamarlo; solo se registran una vez.
    /// </summary>
    public static IServiceCollection AgregarMultiempresa(this IServiceCollection servicios)
    {
        servicios.TryAddScoped<EmpresaActual>();
        servicios.TryAddScoped<IEmpresaActual>(sp => sp.GetRequiredService<EmpresaActual>());
        servicios.TryAddScoped<UsuarioActual>();
        servicios.TryAddScoped<IUsuarioActual>(sp => sp.GetRequiredService<UsuarioActual>());
        return servicios;
    }
}
