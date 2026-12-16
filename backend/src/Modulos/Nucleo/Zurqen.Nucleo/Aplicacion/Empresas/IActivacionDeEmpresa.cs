namespace Zurqen.Nucleo.Aplicacion.Empresas;

/// <summary>
/// Fija la empresa activa del alcance cuando todavía no hay sesión en ella: al crear una empresa y sus datos en la
/// misma operación, y al registrar en la bitácora el inicio de sesión, el bloqueo o un comando de consola. RLS exige
/// que la empresa de cada fila nueva sea la activa (<c>WITH CHECK</c>).
/// </summary>
public interface IActivacionDeEmpresa
{
    void Activar(Guid empresaId);
}
