using Zurqen.Nucleo.Aplicacion.Multiempresa;

namespace Zurqen.Nucleo.Infraestructura.Multiempresa;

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
