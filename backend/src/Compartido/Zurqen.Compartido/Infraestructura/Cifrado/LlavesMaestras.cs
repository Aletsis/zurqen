using System.Globalization;
using Zurqen.Compartido.Aplicacion.Cifrado;

namespace Zurqen.Compartido.Infraestructura.Cifrado;

/// <summary>
/// Llaves maestras leídas al arrancar (S2, D5). En el servidor están en una carpeta, una por archivo:
/// <c>1.llave</c>, <c>2.llave</c>… La de número más alto cifra lo nuevo; las anteriores siguen abriendo lo que ya
/// cifraron, así que no se borran.
/// </summary>
public sealed class LlavesMaestras : IProveedorLlaves
{
    public const int Bytes = 32;

    public const string Extension = ".llave";

    private readonly IReadOnlyDictionary<int, byte[]> porVersion;

    private LlavesMaestras(IReadOnlyDictionary<int, byte[]> porVersion) => this.porVersion = porVersion;

    public int VersionActual => porVersion.Keys.Max();

    public ReadOnlyMemory<byte> Obtener(int version) => porVersion.TryGetValue(version, out var llave)
        ? llave
        : throw new InvalidOperationException(
            $"Falta la versión {version} de la llave maestra: hay secretos cifrados con ella.");

    /// <summary>Una sola llave, la versión 1, en base64.</summary>
    /// <param name="origen">De dónde salió, para decirlo si no sirve; el mensaje nunca lleva la llave.</param>
    public static LlavesMaestras DeValor(string valor, string origen) => new(new Dictionary<int, byte[]>
    {
        [1] = Decodificar(valor, origen),
    });

    public static LlavesMaestras DeCarpeta(string carpeta)
    {
        if (!Directory.Exists(carpeta))
        {
            throw new InvalidOperationException($"No existe la carpeta de la llave maestra: {carpeta}.");
        }

        var llaves = new Dictionary<int, byte[]>();
        foreach (var archivo in Directory.EnumerateFiles(carpeta, $"*{Extension}"))
        {
            if (!int.TryParse(
                    Path.GetFileNameWithoutExtension(archivo), NumberStyles.None, CultureInfo.InvariantCulture, out var version)
                || version < 1
                || llaves.ContainsKey(version))
            {
                throw new InvalidOperationException(
                    $"{archivo} no tiene un nombre válido: el de una llave maestra es su versión, por ejemplo 1.llave.");
            }

            ExigirQueSoloLaLeaElDueno(archivo);
            llaves[version] = Decodificar(File.ReadAllText(archivo), archivo);
        }

        return llaves.Count > 0
            ? new LlavesMaestras(llaves)
            : throw new InvalidOperationException($"No hay ninguna llave maestra en {carpeta}; falta 1.llave.");
    }

    private static void ExigirQueSoloLaLeaElDueno(string archivo)
    {
        const UnixFileMode DeOtros = UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute
            | UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;
        if (!OperatingSystem.IsWindows() && (File.GetUnixFileMode(archivo) & DeOtros) != 0)
        {
            throw new InvalidOperationException(
                $"Otros usuarios del servidor tienen acceso a {archivo}; déjalo solo para el usuario del servicio "
                + "(chmod 600).");
        }
    }

    private static byte[] Decodificar(string texto, string origen)
    {
        var llave = new byte[Bytes];
        return Convert.TryFromBase64String(texto.Trim(), llave, out var escritos) && escritos == Bytes
            ? llave
            : throw new InvalidOperationException(
                $"{origen} no es una llave maestra: deben ser 32 bytes aleatorios en base64 (openssl rand -base64 32).");
    }
}
