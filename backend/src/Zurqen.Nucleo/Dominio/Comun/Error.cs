namespace Zurqen.Nucleo.Dominio.Comun;

/// <summary>
/// Falla esperada de una operación. Cada tipo concreto expresa una categoría distinta
/// (validación, conflicto, no encontrado, regla de negocio) que la capa HTTP traduce a su código.
/// </summary>
public abstract record Error(string Mensaje);

/// <summary>Datos de entrada inválidos, con los mensajes agrupados por campo.</summary>
public sealed record ErrorDeValidacion(IReadOnlyDictionary<string, string[]> Errores)
    : Error("Uno o más datos no son válidos.")
{
    public static ErrorDeValidacion EnCampo(string campo, string mensaje) =>
        new(new Dictionary<string, string[]> { [campo] = [mensaje] });
}

/// <summary>La operación choca con el estado actual (por ejemplo, un registro duplicado).</summary>
public sealed record ErrorDeConflicto(string Mensaje) : Error(Mensaje);

/// <summary>El recurso pedido no existe para la empresa activa.</summary>
public sealed record ErrorNoEncontrado(string Mensaje) : Error(Mensaje);

/// <summary>Los datos son válidos pero una regla de negocio impide la operación.</summary>
public sealed record ErrorDeRegla(string Mensaje) : Error(Mensaje);
