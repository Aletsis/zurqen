namespace Zurqen.Nucleo.Dominio.Comun;

/// <summary>
/// Resultado de una operación que puede fallar por una regla de negocio o de validación.
/// Las reglas regresan un <see cref="Error"/>; las excepciones quedan para fallas inesperadas.
/// </summary>
public class Resultado
{
    protected Resultado(Error? error) => Error = error;

    /// <summary>Null cuando la operación tuvo éxito.</summary>
    public Error? Error { get; }

    public bool EsExito => Error is null;

    public static Resultado Exito() => new(null);

    public static Resultado Fallo(Error error) => new(error ?? throw new ArgumentNullException(nameof(error)));

    public static implicit operator Resultado(Error error) => Fallo(error);
}

/// <summary>Resultado que, si tuvo éxito, lleva un valor.</summary>
public sealed class Resultado<T> : Resultado
{
    private readonly T? valor;

    private Resultado(T valor) : base(null) => this.valor = valor;

    private Resultado(Error error) : base(error ?? throw new ArgumentNullException(nameof(error)))
    {
    }

    /// <summary>El valor del éxito. Leerlo en un fallo es un error de programación.</summary>
    public T Valor => EsExito
        ? valor!
        : throw new InvalidOperationException($"No hay valor: la operación falló ({Error!.Mensaje}).");

    public static Resultado<T> Exito(T valor) => new(valor);

    public static new Resultado<T> Fallo(Error error) => new(error);

    public static implicit operator Resultado<T>(T valor) => Exito(valor);

    public static implicit operator Resultado<T>(Error error) => Fallo(error);

    /// <summary>Transforma el valor del éxito y propaga el error sin tocarlo.</summary>
    public Resultado<TNuevo> Mapear<TNuevo>(Func<T, TNuevo> transformar) =>
        EsExito ? transformar(valor!) : Error!;
}
