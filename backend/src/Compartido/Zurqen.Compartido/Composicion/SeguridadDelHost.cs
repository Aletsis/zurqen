using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;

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
    private static string[] RolesProhibidos => ["postgres", "zurqen_owner"];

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

    /// <summary>Modo de instalación (RNF-SEG-06): <c>Dedicada</c> o <c>Compartida</c>.</summary>
    public const string ClaveModoDeInstalacion = "Zurqen:Instalacion";

    /// <summary>
    /// Lee el modo de instalación de la configuración. Es obligatorio fuera de desarrollo; en desarrollo, si falta, es
    /// <see cref="ModoDeInstalacion.Dedicada"/>, como la V1. Un valor que no es ninguno de los dos no sirve en ningún
    /// entorno. Regresa el modo o por qué no se pudo leer.
    /// </summary>
    public static (ModoDeInstalacion? Modo, string? Problema) LeerModoDeInstalacion(
        string? valor, IHostEnvironment entorno)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return entorno.IsDevelopment()
                ? (ModoDeInstalacion.Dedicada, null)
                : (null, $"Falta {ClaveModoDeInstalacion}: el modo de instalación, Dedicada (un solo dueño y sus "
                    + "empresas) o Compartida (SaaS). Defínelo en la configuración del servidor; ZURQEN nunca lo "
                    + "deduce de la petición.");
        }

        return ModosDeInstalacion.Interpretar(valor) is { } modo
            ? (modo, null)
            : (null, $"{ClaveModoDeInstalacion} vale \"{valor}\"; debe ser Dedicada o Compartida.");
    }

    /// <summary>
    /// Detiene el arranque si el modo de instalación falta o no es válido, y lo registra como
    /// <see cref="InstalacionConfigurada"/>. Que la base diga lo mismo lo revisa el Núcleo al arrancar.
    /// </summary>
    public static void ExigirModoDeInstalacion(this IHostApplicationBuilder builder)
    {
        var (modo, problema) =
            LeerModoDeInstalacion(builder.Configuration[ClaveModoDeInstalacion], builder.Environment);
        if (problema is not null)
        {
            throw new InvalidOperationException(problema);
        }

        builder.Services.AddSingleton(new InstalacionConfigurada(modo!.Value));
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

    /// <summary>Carpeta de los archivos de las empresas: logotipo y, después, XML y PDF (S2, D6).</summary>
    public const string ClaveCarpetaDeArchivos = "Zurqen:Archivos:Carpeta";

    /// <summary>
    /// Registra <see cref="IAlmacenArchivos"/> en disco, en <see cref="ClaveCarpetaDeArchivos"/>. Es obligatoria fuera de
    /// desarrollo, para que los archivos queden donde se respaldan; en desarrollo, si falta, se usa <c>Zurqen/archivos</c>
    /// en la carpeta de datos locales del usuario. Tiene que ser una ruta absoluta: una relativa cambiaría según desde
    /// dónde se arranque el proceso, y la API y el Worker usarían carpetas distintas.
    /// </summary>
    public static void AgregarAlmacenDeArchivos(this IHostApplicationBuilder builder)
    {
        var carpeta = builder.Configuration[ClaveCarpetaDeArchivos];
        if (string.IsNullOrWhiteSpace(carpeta))
        {
            if (!builder.Environment.IsDevelopment())
            {
                throw new InvalidOperationException(
                    $"Falta {ClaveCarpetaDeArchivos}: la carpeta donde se guardan los archivos de las empresas, como el "
                    + "logotipo. Defínela fuera del repositorio, legible solo por el usuario del servicio, la misma en la "
                    + "API y el Worker.");
            }

            carpeta = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
                NombreDeAplicacion,
                "archivos");
        }

        if (!Path.IsPathFullyQualified(carpeta))
        {
            throw new InvalidOperationException(
                $"{ClaveCarpetaDeArchivos} vale \"{carpeta}\"; debe ser una ruta absoluta.");
        }

        builder.Services.AddSingleton(new CarpetaDeArchivos(carpeta));
        builder.Services.AddScoped<IAlmacenArchivos, AlmacenArchivosEnDisco>();
    }
}
