using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Usuarios;

/// <summary>
/// Acceso de una persona a una empresa, con una o varias funciones (RF-NUC-03). Sin una membresía activa la persona
/// no puede entrar a esa empresa.
/// </summary>
public sealed class Membresia : EntidadDeEmpresa
{
    private List<Funcion> funciones = [];

    /// <summary>Para EF Core.</summary>
    private Membresia()
    {
    }

    private Membresia(Guid usuarioId, List<Funcion> funciones)
    {
        UsuarioId = usuarioId;
        this.funciones = funciones;
    }

    public Guid UsuarioId { get; private set; }

    /// <summary>Sin repetir y en el orden de <see cref="Funcion"/>.</summary>
    public IReadOnlyList<Funcion> Funciones => funciones;

    public bool Activa { get; private set; } = true;

    public static Resultado<Membresia> Crear(Guid usuarioId, IEnumerable<Funcion> funciones)
    {
        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("El id de usuario no puede ser vacío.", nameof(usuarioId));
        }

        var lista = funciones.Distinct().Order().ToList();
        if (lista.Count == 0)
        {
            return ErrorDeValidacion.EnCampo("funciones", "Elige al menos una función.");
        }

        if (!lista.All(Enum.IsDefined))
        {
            return ErrorDeValidacion.EnCampo("funciones", "Una de las funciones no existe.");
        }

        return new Membresia(usuarioId, lista);
    }

    public bool Tiene(Funcion funcion) => funciones.Contains(funcion);

    public void Desactivar() => Activa = false;
}
