namespace Zurqen.Nucleo.Aplicacion.Empresas;

/// <summary>
/// Fija la empresa activa del alcance. Solo para casos de uso que crean una empresa y sus datos en la misma
/// operación: RLS exige que la empresa de cada fila nueva sea la activa (<c>WITH CHECK</c>).
/// </summary>
public interface IActivacionDeEmpresa
{
    void Activar(Guid empresaId);
}
