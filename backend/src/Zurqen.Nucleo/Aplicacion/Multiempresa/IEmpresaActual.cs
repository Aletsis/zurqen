namespace Zurqen.Nucleo.Aplicacion.Multiempresa;

/// <summary>Empresa activa de la petición o del proceso en curso.</summary>
public interface IEmpresaActual
{
    /// <summary>Null cuando no hay empresa activa: la base de datos no devolverá filas de ninguna empresa.</summary>
    Guid? EmpresaId { get; }
}
