namespace Zurqen.Nucleo.Multiempresa;

/// <summary>Empresa activa de la petición o del proceso en curso.</summary>
public interface IEmpresaActual
{
    /// <summary>Null cuando no hay empresa activa: la base de datos no devolverá filas de ninguna empresa.</summary>
    Guid? EmpresaId { get; }
}

/// <summary>Implementación con alcance por petición; la llena el middleware de la API.</summary>
public sealed class EmpresaActual : IEmpresaActual
{
    public Guid? EmpresaId { get; private set; }

    public void Establecer(Guid empresaId)
    {
        if (empresaId == Guid.Empty)
        {
            throw new ArgumentException("El id de empresa no puede ser vacío.", nameof(empresaId));
        }

        if (EmpresaId is not null && EmpresaId != empresaId)
        {
            throw new InvalidOperationException("La empresa activa ya fue establecida para este alcance.");
        }

        EmpresaId = empresaId;
    }
}

/// <summary>Entidad que pertenece a una empresa y está protegida por Row-Level Security.</summary>
public interface IEntidadDeEmpresa
{
    Guid EmpresaId { get; set; }
}
