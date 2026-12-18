using Microsoft.EntityFrameworkCore;
using Zurqen.Nucleo.Aplicacion.Modulos;
using Zurqen.Nucleo.Dominio.Modulos;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Infraestructura.Modulos;

public sealed class ModulosDeEmpresaRepositorioEf(NucleoDbContext db) : IModulosDeEmpresaRepositorio
{
    public async Task<IReadOnlyList<ModuloDeEmpresa>> ListarAsync(CancellationToken ct) =>
        await db.ModulosDeEmpresa.AsNoTracking().ToListAsync(ct);

    public async Task<IReadOnlyList<ModuloDeEmpresa>> ListarParaCambiarAsync(CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
        {
            await db.Database.BeginTransactionAsync(ct);
        }

        // La fila de la empresa es el candado: también cubre los módulos que aún no tienen fila.
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM nucleo.empresas WHERE id = public.app_empresa_actual() FOR UPDATE", ct);
        return await db.ModulosDeEmpresa.ToListAsync(ct);
    }

    public void Agregar(ModuloDeEmpresa modulo) => db.ModulosDeEmpresa.Add(modulo);
}
