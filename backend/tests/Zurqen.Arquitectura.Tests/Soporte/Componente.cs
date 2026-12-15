namespace Zurqen.Arquitectura.Tests.Soporte;

public enum TipoDeComponente
{
    /// <summary><c>Zurqen.Compartido</c>: clases base, no es módulo.</summary>
    Compartido,

    /// <summary><c>Zurqen.Api</c> y <c>Zurqen.Worker</c>: solo componen módulos.</summary>
    Host,

    /// <summary><c>Zurqen.&lt;Modulo&gt;</c> en <c>src/Modulos/&lt;Modulo&gt;/</c>.</summary>
    Implementacion,

    /// <summary><c>Zurqen.&lt;Modulo&gt;.Contratos</c>: lo único que otros módulos pueden referenciar.</summary>
    Contratos,
}

/// <summary>Un proyecto de <c>backend/src</c>, clasificado por su nombre y su carpeta.</summary>
/// <param name="Modulo">Nombre del módulo (por ejemplo <c>Nucleo</c>); null para Compartido y los hosts.</param>
public sealed record Componente(string Nombre, TipoDeComponente Tipo, string? Modulo = null)
{
    public const string Compartido = "Zurqen.Compartido";

    /// <summary>Regla 4: la base compartida no depende de ningún otro módulo.</summary>
    public static readonly IReadOnlySet<string> ModulosBase = new HashSet<string> { "Nucleo", "Fiscal" };

    public bool EsDeModuloBase => Modulo is not null && ModulosBase.Contains(Modulo);

    public override string ToString() => Nombre;
}
