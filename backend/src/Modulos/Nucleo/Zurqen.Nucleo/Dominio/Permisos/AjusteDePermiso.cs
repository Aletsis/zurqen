using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Permisos;

/// <summary>
/// Un permiso de una función que la empresa cambió respecto de su plantilla (RF-NUC-03, S1 D5). Solo se guardan las
/// diferencias, así que un permiso nuevo toma el valor de la plantilla sin migrar datos.
/// </summary>
public sealed class AjusteDePermiso : EntidadDeEmpresa
{
    /// <summary>Para EF Core.</summary>
    private AjusteDePermiso()
    {
        Permiso = string.Empty;
    }

    private AjusteDePermiso(Guid funcionId, string permiso, bool concedido)
    {
        FuncionId = funcionId;
        Permiso = permiso;
        Concedido = concedido;
    }

    public Guid FuncionId { get; private set; }

    /// <summary>
    /// Por nombre: legible en SQL y estable si cambia el orden del enum. Un nombre que no está disponible en la empresa
    /// (de un módulo inactivo o retirado) se ignora al leer, pero no se borra.
    /// </summary>
    public string Permiso { get; private set; }

    public bool Concedido { get; private set; }

    public static AjusteDePermiso Crear(Guid funcionId, Permiso permiso, bool concedido) =>
        new(funcionId, permiso.ToString(), concedido);
}
