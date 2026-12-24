using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Dominio.Pac;

namespace Zurqen.Facturacion.Infraestructura.Pac;

/// <summary>
/// Los PAC registrados (S3, D10). El simulado solo existe en desarrollo. Producción se ofrece solo si el servidor la habilita:
/// así una instalación de pruebas no puede emitir un CFDI con validez fiscal.
/// </summary>
public sealed class ProveedoresDePac(
    IEnumerable<IProveedorTimbrado> registrados, IHostEnvironment entorno, IConfiguration configuracion) : IProveedoresDePac
{
    public const string ClaveProduccion = "Zurqen:Pac:Produccion";

    private readonly bool conProduccion = configuracion.GetValue<bool>(ClaveProduccion);

    public IReadOnlyList<IProveedorTimbrado> Todos { get; } =
        [.. registrados.Where(p => p is not PacSimulado || entorno.IsDevelopment())];

    public IReadOnlyList<AmbienteDelPac> AmbientesDe(IProveedorTimbrado proveedor) =>
        [.. proveedor.Ambientes.Where(a => conProduccion || a == AmbienteDelPac.Pruebas)];

    public IProveedorTimbrado? Buscar(string clave, AmbienteDelPac ambiente) =>
        Todos.SingleOrDefault(p => p.Clave == clave && AmbientesDe(p).Contains(ambiente));
}
