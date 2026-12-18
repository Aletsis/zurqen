using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Zurqen.Compartido.Aplicacion;

namespace Zurqen.Compartido.Infraestructura;

/// <summary>Carpeta raíz de los archivos (<c>Zurqen:Archivos:Carpeta</c>), fuera del repositorio.</summary>
public sealed record CarpetaDeArchivos(string Ruta);

/// <summary>
/// Archivos en el disco del servidor (S2, D6): <c>&lt;carpeta&gt;/&lt;empresa&gt;/&lt;clave&gt;</c>. En Linux y macOS las
/// carpetas y los archivos que crea solo los lee el usuario del servicio.
/// </summary>
public sealed partial class AlmacenArchivosEnDisco(
    CarpetaDeArchivos carpeta, IEmpresaActual empresaActual, ILogger<AlmacenArchivosEnDisco> registro)
    : IAlmacenArchivos
{
    private const UnixFileMode SoloElDueno = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    public async Task GuardarAsync(string clave, ReadOnlyMemory<byte> contenido, CancellationToken ct)
    {
        var ruta = Ruta(clave);
        CrearCarpeta(Path.GetDirectoryName(ruta)!);

        // Se escribe aparte y se renombra: nadie lee un archivo a medias, ni siquiera si el proceso se cae.
        var temporal = $"{ruta}.{Guid.NewGuid():N}.tmp";
        try
        {
            var opciones = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
            {
                opciones.UnixCreateMode = SoloElDueno;
            }

            await using (var archivo = new FileStream(temporal, opciones))
            {
                await archivo.WriteAsync(contenido, ct);
            }

            File.Move(temporal, ruta, overwrite: true);
        }
        finally
        {
            File.Delete(temporal);
        }
    }

    public async Task<byte[]?> LeerAsync(string clave, CancellationToken ct)
    {
        var ruta = Ruta(clave);
        return File.Exists(ruta) ? await File.ReadAllBytesAsync(ruta, ct) : null;
    }

    public Task BorrarAsync(string clave, CancellationToken ct)
    {
        var ruta = Ruta(clave);
        try
        {
            if (File.Exists(ruta))
            {
                File.Delete(ruta);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            NoSePudoBorrar(registro, ruta, e);
        }

        return Task.CompletedTask;
    }

    private string Ruta(string clave)
    {
        if (!Forma().IsMatch(clave))
        {
            throw new ArgumentException($"La clave de archivo \"{clave}\" no es válida.", nameof(clave));
        }

        var empresaId = empresaActual.EmpresaId
            ?? throw new InvalidOperationException("Los archivos exigen una empresa activa.");
        return Path.Combine(carpeta.Ruta, empresaId.ToString("D"), Path.Combine(clave.Split('/')));
    }

    private static void CrearCarpeta(string ruta)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(ruta);
            return;
        }

        // De una en una: CreateDirectory solo aplica los permisos a la última carpeta que crea.
        if (!Directory.Exists(ruta))
        {
            CrearCarpeta(Path.GetDirectoryName(ruta)!);
            Directory.CreateDirectory(ruta, SoloElDueno | UnixFileMode.UserExecute);
        }
    }

    [GeneratedRegex(@"\A[a-z0-9-]+(/[a-z0-9-]+)*\.[a-z0-9]+\z")]
    private static partial Regex Forma();

    [LoggerMessage(LogLevel.Warning, "No se pudo borrar el archivo {Ruta}; queda huérfano.")]
    private static partial void NoSePudoBorrar(ILogger registro, string ruta, Exception causa);
}
