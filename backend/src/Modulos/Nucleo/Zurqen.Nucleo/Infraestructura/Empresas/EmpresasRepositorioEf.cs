using Microsoft.EntityFrameworkCore;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Infraestructura.Empresas;

public sealed class EmpresasRepositorioEf(NucleoDbContext db) : IEmpresasRepositorio
{
    public Task<Empresa?> ObtenerAsync(Guid id, CancellationToken ct) =>
        db.Empresas.AsNoTracking().SingleOrDefaultAsync(e => e.Id == id, ct);

    public Task<Empresa?> ObtenerParaCambiarAsync(Guid id, CancellationToken ct) =>
        db.Empresas.SingleOrDefaultAsync(e => e.Id == id, ct);

    public void Agregar(Empresa empresa) => db.Empresas.Add(empresa);
}
