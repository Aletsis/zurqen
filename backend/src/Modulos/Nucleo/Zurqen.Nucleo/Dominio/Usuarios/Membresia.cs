using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Funciones;

namespace Zurqen.Nucleo.Dominio.Usuarios;

/// <summary>
/// Acceso de una persona a una empresa, con una o varias de las funciones de esa empresa (RF-NUC-03). Sin una
/// membresía activa la persona no puede entrar a esa empresa.
/// </summary>
public sealed class Membresia : EntidadDeEmpresa
{
    private readonly List<FuncionDeMembresia> funciones = [];

    /// <summary>Para EF Core.</summary>
    private Membresia()
    {
    }

    private Membresia(Guid usuarioId, IEnumerable<Guid> funcionIds)
    {
        UsuarioId = usuarioId;
        funciones.AddRange(funcionIds.Select(id => new FuncionDeMembresia(Id, id)));
    }

    public Guid UsuarioId { get; private set; }

    public IReadOnlyCollection<FuncionDeMembresia> Funciones => funciones;

    /// <summary>Ids de sus funciones, sin repetir y ordenados.</summary>
    public IReadOnlyList<Guid> FuncionIds => funciones.Select(f => f.FuncionId).Order().ToList();

    public bool Activa { get; private set; } = true;

    /// <summary>
    /// <paramref name="funcionIds"/> deben ser de funciones de la empresa: la llave foránea
    /// (<c>empresa_id</c>, <c>funcion_id</c>) rechaza las de otra.
    /// </summary>
    public static Resultado<Membresia> Crear(Guid usuarioId, IEnumerable<Guid> funcionIds)
    {
        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("El id de usuario no puede ser vacío.", nameof(usuarioId));
        }

        var lista = funcionIds.Distinct().ToList();
        if (lista.Count == 0)
        {
            return ErrorDeValidacion.EnCampo("funciones", MensajesDeFunciones.SinFunciones);
        }

        if (lista.Contains(Guid.Empty))
        {
            return ErrorDeValidacion.EnCampo("funciones", MensajesDeFunciones.FuncionNoExiste);
        }

        return new Membresia(usuarioId, lista);
    }

    public bool Tiene(Guid funcionId) => funciones.Any(f => f.FuncionId == funcionId);

    public void Desactivar() => Activa = false;
}
