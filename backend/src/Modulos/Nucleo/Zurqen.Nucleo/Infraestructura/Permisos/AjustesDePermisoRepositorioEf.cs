using Microsoft.EntityFrameworkCore;
using Zurqen.Nucleo.Aplicacion.Permisos;
using Zurqen.Nucleo.Dominio.Permisos;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Infraestructura.Permisos;

public sealed class AjustesDePermisoRepositorioEf(NucleoDbContext db) : IAjustesDePermisoRepositorio
{
    public async Task<IReadOnlyList<AjusteDePermiso>> ListarAsync(CancellationToken ct) =>
        await db.PermisosDeFuncion.ToListAsync(ct);

    public void Agregar(AjusteDePermiso ajuste) => db.PermisosDeFuncion.Add(ajuste);

    public void Quitar(AjusteDePermiso ajuste) => db.PermisosDeFuncion.Remove(ajuste);
}
