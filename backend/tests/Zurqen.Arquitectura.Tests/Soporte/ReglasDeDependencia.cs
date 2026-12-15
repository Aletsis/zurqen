namespace Zurqen.Arquitectura.Tests.Soporte;

/// <summary>
/// Reglas de dependencia entre proyectos (CLAUDE.md, reglas 1, 4 y 5). Función pura sobre los nombres de los
/// proyectos referenciados, para poder probarla con referencias inventadas.
/// </summary>
public static class ReglasDeDependencia
{
    /// <summary>Una línea por cada referencia prohibida; vacía si todo cumple.</summary>
    public static IReadOnlyList<string> Violaciones(
        IReadOnlyCollection<Componente> componentes,
        Func<Componente, IEnumerable<string>> referenciasDe)
    {
        var porNombre = componentes.ToDictionary(c => c.Nombre);
        var violaciones = new List<string>();

        foreach (var origen in componentes)
        {
            foreach (var nombre in referenciasDe(origen).Distinct().Order())
            {
                if (!porNombre.TryGetValue(nombre, out var destino) || destino == origen)
                {
                    continue;
                }

                if (Motivo(origen, destino) is { } motivo)
                {
                    violaciones.Add($"{origen} no puede referenciar {destino}: {motivo}");
                }
            }
        }

        return violaciones;
    }

    private static string? Motivo(Componente origen, Componente destino)
    {
        if (destino.Tipo == TipoDeComponente.Host)
        {
            return "nadie depende de un host.";
        }

        return origen.Tipo switch
        {
            TipoDeComponente.Host => null,
            TipoDeComponente.Compartido => "Compartido no depende de ningún módulo.",
            _ when destino.Tipo == TipoDeComponente.Compartido => null,
            _ when destino.Modulo == origen.Modulo => origen.Tipo == TipoDeComponente.Contratos
                ? "los contratos no dependen de la implementación de su módulo."
                : null,
            _ when origen.EsDeModuloBase => "Núcleo y Fiscal no dependen de ningún otro módulo (regla 4).",
            _ when destino.Tipo == TipoDeComponente.Implementacion =>
                $"un módulo solo referencia {destino}.Contratos, nunca su implementación (regla 1).",
            _ => null,
        };
    }
}
