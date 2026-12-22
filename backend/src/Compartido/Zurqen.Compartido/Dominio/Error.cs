namespace Zurqen.Compartido.Dominio;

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

    /// <summary>
    /// Junta los errores de validación de varias partes para mostrarlos todos a la vez; null si ninguna los tiene. Los
    /// errores de otro tipo se ignoran: quien llama los revisa antes o después.
    /// </summary>
    public static ErrorDeValidacion? Unir(params Error?[] errores)
    {
        var porCampo = errores
            .OfType<ErrorDeValidacion>()
            .SelectMany(e => e.Errores)
            .GroupBy(par => par.Key)
            .ToDictionary(g => g.Key, g => g.SelectMany(par => par.Value).ToArray());
        return porCampo.Count > 0 ? new ErrorDeValidacion(porCampo) : null;
    }

    /// <summary>
    /// Los mismos errores, con cada campo dentro de <paramref name="objeto"/> ("calle" pasa a ser "domicilio.calle"), para
    /// que cada uno llegue a su campo cuando el objeto va dentro de otro.
    /// </summary>
    public ErrorDeValidacion Dentro(string objeto) =>
        new(Errores.ToDictionary(par => $"{objeto}.{par.Key}", par => par.Value));
}

/// <summary>La operación choca con el estado actual (por ejemplo, un registro duplicado).</summary>
public sealed record ErrorDeConflicto(string Mensaje) : Error(Mensaje);

/// <summary>El recurso pedido no existe para la empresa activa.</summary>
public sealed record ErrorNoEncontrado(string Mensaje) : Error(Mensaje);

/// <summary>Los datos son válidos pero una regla de negocio impide la operación.</summary>
public sealed record ErrorDeRegla(string Mensaje) : Error(Mensaje);

/// <summary>No hay una sesión válida o las credenciales no son correctas.</summary>
public sealed record ErrorDeAutenticacion(string Mensaje) : Error(Mensaje);

/// <summary>Hay sesión, pero la persona no puede hacer esta operación.</summary>
public sealed record ErrorDeAcceso(string Mensaje) : Error(Mensaje);

/// <summary>La cuenta está bloqueada temporalmente; <paramref name="Hasta"/> es la hora de desbloqueo en UTC.</summary>
public sealed record ErrorDeBloqueo(string Mensaje, DateTimeOffset Hasta) : Error(Mensaje);
