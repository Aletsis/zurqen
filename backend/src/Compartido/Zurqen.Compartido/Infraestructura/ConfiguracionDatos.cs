using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;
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
            .UseNpgsql(connectionString, npgsql => npgsql.ConHistorial(esquema))
            .ConMultiempresa(empresaActual, usuarioActual);

    /// <summary>Las mismas opciones sobre una conexión que comparten varios contextos (S2, D4).</summary>
    public static DbContextOptionsBuilder UsarZurqen(
        this DbContextOptionsBuilder options,
        DbConnection conexion,
        IEmpresaActual empresaActual,
        string esquema,
        IUsuarioActual? usuarioActual = null) =>
        options
            .UseNpgsql(conexion, npgsql => npgsql.ConHistorial(esquema))
            .ConMultiempresa(empresaActual, usuarioActual);

    private static void ConHistorial(this NpgsqlDbContextOptionsBuilder npgsql, string esquema) =>
        npgsql.MigrationsHistoryTable(TablaDeMigraciones, esquema);

    private static DbContextOptionsBuilder ConMultiempresa(
        this DbContextOptionsBuilder options, IEmpresaActual empresaActual, IUsuarioActual? usuarioActual) =>
        options
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(
                new EmpresaRlsInterceptor(empresaActual, usuarioActual),
                new AsignarEmpresaInterceptor(empresaActual));

    /// <summary>
    /// Registra el contexto de un módulo sobre la conexión y la transacción de la petición, que comparten todos, con la
    /// unidad de trabajo que los guarda juntos (S2, D4).
    /// </summary>
    public static IServiceCollection AgregarContexto<T>(
        this IServiceCollection servicios, IConfiguration configuracion, string esquema)
        where T : ContextoDeModulo
    {
        servicios.AgregarMultiempresa();
        // La cadena se lee al crear el contexto: así el documento OpenAPI se genera en el build sin base de datos.
        servicios.TryAddScoped(_ => new NpgsqlConnection(
            configuracion.GetConnectionString("Zurqen")
                ?? throw new InvalidOperationException(
                    "Falta ConnectionStrings:Zurqen. En desarrollo, defínela con dotnet user-secrets (ver README).")));
        servicios.TryAddScoped<TransaccionCompartida>();
        servicios.TryAddScoped<IUnidadDeTrabajo, UnidadDeTrabajoEf>();
        return servicios.AddDbContext<T>((sp, options) => options.UsarZurqen(
            sp.GetRequiredService<NpgsqlConnection>(),
            sp.GetRequiredService<IEmpresaActual>(),
            esquema,
            sp.GetRequiredService<IUsuarioActual>()));
    }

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
