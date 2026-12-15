using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Zurqen.Arquitectura.Tests.Soporte;

/// <summary>
/// Los proyectos de <c>backend/src</c>, descubiertos por convención de carpetas: un módulo nuevo en
/// <c>src/Modulos/&lt;Modulo&gt;/</c> queda cubierto por las reglas sin tocar estas pruebas.
/// </summary>
public static partial class Solucion
{
    public static readonly string RaizBackend = BuscarRaiz();

    public static readonly IReadOnlyList<(Componente Componente, string Csproj)> Proyectos = Descubrir();

    public static IReadOnlyList<Componente> Componentes { get; } = Proyectos.Select(p => p.Componente).ToList();

    public static Assembly Ensamblado(Componente componente) => Assembly.Load(componente.Nombre);

    public static IEnumerable<Componente> DeTipo(TipoDeComponente tipo) => Componentes.Where(c => c.Tipo == tipo);

    /// <summary>Lo declarado en el .csproj más lo que el ensamblado compilado usa de verdad.</summary>
    public static IEnumerable<string> Referencias(Componente componente)
    {
        var csproj = Proyectos.Single(p => p.Componente == componente).Csproj;
        var declaradas = XDocument.Load(csproj).Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value.Replace('\\', '/')));
        var compiladas = Ensamblado(componente).GetReferencedAssemblies().Select(a => a.Name!);
        return declaradas.Concat(compiladas).Where(n => n.StartsWith("Zurqen.", StringComparison.Ordinal));
    }

    private static string BuscarRaiz()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Zurqen.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("No se encontró backend/Zurqen.slnx desde la carpeta de las pruebas.");
    }

    private static List<(Componente, string)> Descubrir()
    {
        var src = Path.Combine(RaizBackend, "src");
        return Directory.EnumerateFiles(src, "*.csproj", SearchOption.AllDirectories)
            .Where(c => !c.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                        && !c.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Select(c => (Clasificar(Path.GetRelativePath(src, c).Replace('\\', '/')), c))
            .OrderBy(p => p.Item1.Nombre, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Clasifica por ruta relativa a <c>src/</c>; una ruta fuera de la convención es un error.</summary>
    public static Componente Clasificar(string rutaRelativa)
    {
        if (RutaDeModulo().Match(rutaRelativa) is { Success: true } m)
        {
            var modulo = m.Groups["modulo"].Value;
            return m.Groups["contratos"].Success
                ? new Componente($"Zurqen.{modulo}.Contratos", TipoDeComponente.Contratos, modulo)
                : new Componente($"Zurqen.{modulo}", TipoDeComponente.Implementacion, modulo);
        }

        return rutaRelativa switch
        {
            "Compartido/Zurqen.Compartido/Zurqen.Compartido.csproj" =>
                new Componente(Componente.Compartido, TipoDeComponente.Compartido),
            _ when RutaDeHost().Match(rutaRelativa) is { Success: true } h =>
                new Componente(h.Groups["nombre"].Value, TipoDeComponente.Host),
            _ => throw new InvalidOperationException(
                $"src/{rutaRelativa} no sigue la convención: Modulos/<Modulo>/Zurqen.<Modulo>[.Contratos]/, " +
                "Compartido/Zurqen.Compartido/ o un host Zurqen.Api / Zurqen.Worker."),
        };
    }

    [GeneratedRegex(@"^Modulos/(?<modulo>[A-Z][A-Za-z]+)/(?<proyecto>Zurqen\.\k<modulo>(?<contratos>\.Contratos)?)/\k<proyecto>\.csproj$")]
    private static partial Regex RutaDeModulo();

    [GeneratedRegex(@"^(?<nombre>Zurqen\.(Api|Worker))/\k<nombre>\.csproj$")]
    private static partial Regex RutaDeHost();
}
