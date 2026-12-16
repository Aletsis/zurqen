using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Usuarios;

/// <summary>
/// Una función de una membresía (RF-NUC-03). Fila propia con llaves foráneas, para que una función de otra empresa
/// o una que ya no existe no pueda quedar asignada.
/// </summary>
public sealed class FuncionDeMembresia : EntidadDeEmpresa
{
    /// <summary>Para EF Core.</summary>
    private FuncionDeMembresia()
    {
    }

    internal FuncionDeMembresia(Guid membresiaId, Guid funcionId)
    {
        MembresiaId = membresiaId;
        FuncionId = funcionId;
    }

    public Guid MembresiaId { get; private set; }

    public Guid FuncionId { get; private set; }
}
