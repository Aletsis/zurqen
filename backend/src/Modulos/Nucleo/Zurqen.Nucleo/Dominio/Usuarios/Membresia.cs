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

    private Membresia(Guid usuarioId, IEnumerable<Guid> funcionIds, NumeroDeEmpleado? numeroDeEmpleado)
    {
        UsuarioId = usuarioId;
        NumeroDeEmpleado = numeroDeEmpleado;
        funciones.AddRange(funcionIds.Select(id => new FuncionDeMembresia(Id, id)));
    }

    public Guid UsuarioId { get; private set; }

    public IReadOnlyCollection<FuncionDeMembresia> Funciones => funciones;

    /// <summary>Ids de sus funciones, sin repetir y ordenados.</summary>
    public IReadOnlyList<Guid> FuncionIds => funciones.Select(f => f.FuncionId).Order().ToList();

    public bool Activa { get; private set; } = true;

    /// <summary>
    /// Número de empleado en esta empresa (RF-NUC-11); null si no lo tiene. La base lo hace único en la empresa,
    /// contando las membresías desactivadas.
    /// </summary>
    public NumeroDeEmpleado? NumeroDeEmpleado { get; private set; }

    /// <summary>
    /// <paramref name="funcionIds"/> deben ser de funciones de la empresa: la llave foránea
    /// (<c>empresa_id</c>, <c>funcion_id</c>) rechaza las de otra.
    /// </summary>
    public static Resultado<Membresia> Crear(
        Guid usuarioId, IEnumerable<Guid> funcionIds, NumeroDeEmpleado? numeroDeEmpleado = null)
    {
        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("El id de usuario no puede ser vacío.", nameof(usuarioId));
        }

        var lista = ValidarFunciones(funcionIds);
        if (lista.Error is { } invalido)
        {
            return invalido;
        }

        return new Membresia(usuarioId, lista.Valor, numeroDeEmpleado);
    }

    public bool Tiene(Guid funcionId) => funciones.Any(f => f.FuncionId == funcionId);

    /// <summary>
    /// Deja exactamente estas funciones: quita las que sobran y agrega las nuevas, sin tocar las que siguen. Las reglas
    /// de Dirección las revisa antes <see cref="ReglasDeDireccion"/>.
    /// </summary>
    public Resultado CambiarFunciones(IEnumerable<Guid> funcionIds)
    {
        var lista = ValidarFunciones(funcionIds);
        if (lista.Error is { } invalido)
        {
            return invalido;
        }

        funciones.RemoveAll(f => !lista.Valor.Contains(f.FuncionId));
        funciones.AddRange(lista.Valor.Where(id => !Tiene(id)).Select(id => new FuncionDeMembresia(Id, id)));
        return Resultado.Exito();
    }

    /// <summary>Regresa si cambió. La unicidad en la empresa la revisa antes el caso de uso, y al final la base.</summary>
    public bool CambiarNumeroDeEmpleado(NumeroDeEmpleado? numero)
    {
        if (NumeroDeEmpleado == numero)
        {
            return false;
        }

        NumeroDeEmpleado = numero;
        return true;
    }

    public void Desactivar() => Activa = false;

    private static Resultado<List<Guid>> ValidarFunciones(IEnumerable<Guid> funcionIds)
    {
        var lista = funcionIds.Distinct().ToList();
        if (lista.Count == 0)
        {
            return ErrorDeValidacion.EnCampo("funciones", MensajesDeFunciones.SinFunciones);
        }

        return lista.Contains(Guid.Empty)
            ? ErrorDeValidacion.EnCampo("funciones", MensajesDeFunciones.FuncionNoExiste)
            : lista;
    }
}
