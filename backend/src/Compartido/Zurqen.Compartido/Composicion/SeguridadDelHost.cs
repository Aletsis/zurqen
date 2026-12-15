using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Zurqen.Compartido.Composicion;

/// <summary>
/// Revisiones de configuración que los hosts hacen al arrancar (S1, D9): si algo es inseguro fuera de desarrollo,
/// el proceso no arranca y lo dice, en vez de correr con una configuración que expone datos.
/// </summary>
public static class SeguridadDelHost
{
    /// <summary>Carpeta donde Data Protection guarda sus llaves (cifran la cookie de sesión y los tokens de Identity).</summary>
    public const string ClaveCarpetaDeLlaves = "Zurqen:Llaves:Carpeta";

    /// <summary>Nombre fijo para que las llaves sigan sirviendo aunque cambie la carpeta de la aplicación.</summary>
    public const string NombreDeAplicacion = "Zurqen";

    /// <summary>Roles con los que la aplicación nunca se conecta fuera de desarrollo: se saltan o son dueños del RLS.</summary>
    private static readonly string[] RolesProhibidos = ["postgres", "zurqen_owner"];

    /// <summary>
    /// Regresa por qué la cadena de conexión no sirve fuera de desarrollo, o <c>null</c> si sirve. Sin cadena no hay
    /// nada que revisar: el módulo que la usa avisa que falta. En desarrollo no se revisa.
    /// </summary>
    public static string? ProblemaConLaCadenaDeConexion(string? cadena, IHostEnvironment entorno)
    {
        if (entorno.IsDevelopment() || string.IsNullOrWhiteSpace(cadena))
        {
            return null;
        }

        var usuario = new NpgsqlConnectionStringBuilder(cadena).Username;
        if (string.IsNullOrWhiteSpace(usuario))
        {
            // Sin usuario, Npgsql usa PGUSER o el usuario del sistema operativo, que en el servidor puede ser postgres.
            return "La cadena de conexión ConnectionStrings:Zurqen no indica el usuario (Username); "
                + "fuera de desarrollo debe ser zurqen_app.";
        }

        return RolesProhibidos.Contains(usuario, StringComparer.OrdinalIgnoreCase)
            ? $"La cadena de conexión ConnectionStrings:Zurqen usa el rol {usuario}; fuera de desarrollo ZURQEN solo "
                + "se conecta con zurqen_app, que no puede saltarse el aislamiento entre empresas (RLS)."
            : null;
    }

    /// <summary>Detiene el arranque si la cadena de conexión usa un rol que no debe usar la aplicación.</summary>
    public static void ExigirRolDeAplicacion(this IHostApplicationBuilder builder)
    {
        if (ProblemaConLaCadenaDeConexion(builder.Configuration.GetConnectionString("Zurqen"), builder.Environment)
            is { } problema)
        {
            throw new InvalidOperationException(problema);
        }
    }

    /// <summary>
    /// Guarda las llaves de Data Protection en <see cref="ClaveCarpetaDeLlaves"/>, fuera del repositorio. Es obligatoria
    /// fuera de desarrollo: sin ella las llaves se perderían al reiniciar y todas las sesiones se cerrarían. En
    /// desarrollo, si falta, se usa la carpeta predeterminada del usuario (~/.aspnet/DataProtection-Keys).
    /// </summary>
    public static void AgregarLlavesDeProteccion(this IHostApplicationBuilder builder)
    {
        var proteccion = builder.Services.AddDataProtection().SetApplicationName(NombreDeAplicacion);
        var carpeta = builder.Configuration[ClaveCarpetaDeLlaves];

        if (!string.IsNullOrWhiteSpace(carpeta))
        {
            proteccion.PersistKeysToFileSystem(new DirectoryInfo(carpeta));
        }
        else if (!builder.Environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                $"Falta {ClaveCarpetaDeLlaves}: la carpeta donde se guardan las llaves que cifran las sesiones. "
                + "Defínela fuera del repositorio, legible solo por el usuario del servicio.");
        }
    }
}
