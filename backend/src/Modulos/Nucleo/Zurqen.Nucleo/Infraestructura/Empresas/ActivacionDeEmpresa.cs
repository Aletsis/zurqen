using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Empresas;

namespace Zurqen.Nucleo.Infraestructura.Empresas;

public sealed class ActivacionDeEmpresa(EmpresaActual empresaActual) : IActivacionDeEmpresa
{
    public void Activar(Guid empresaId) => empresaActual.Establecer(empresaId);
}
