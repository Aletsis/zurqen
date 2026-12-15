namespace Zurqen.Nucleo.Dominio.Comun;

/// <summary>
/// Entidad que pertenece a una empresa y está protegida por Row-Level Security.
/// La empresa se asigna una sola vez, normalmente al guardar, con la empresa activa.
/// </summary>
public abstract class EntidadDeEmpresa : Entidad
{
    public Guid EmpresaId { get; private set; }

    public bool TieneEmpresa => EmpresaId != Guid.Empty;

    public void AsignarEmpresa(Guid empresaId)
    {
        if (empresaId == Guid.Empty)
        {
            throw new ArgumentException("El id de empresa no puede ser vacío.", nameof(empresaId));
        }

        if (TieneEmpresa && EmpresaId != empresaId)
        {
            throw new InvalidOperationException("La entidad ya pertenece a otra empresa.");
        }

        EmpresaId = empresaId;
    }
}
