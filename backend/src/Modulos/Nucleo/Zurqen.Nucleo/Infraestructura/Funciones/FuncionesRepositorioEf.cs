using Microsoft.EntityFrameworkCore;
using Zurqen.Nucleo.Aplicacion.Funciones;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Infraestructura.Funciones;

public sealed class FuncionesRepositorioEf(NucleoDbContext db) : IFuncionesRepositorio
{
    public async Task<IReadOnlyList<Funcion>> ListarAsync(CancellationToken ct) =>
        Funcion.EnOrden(await db.Funciones.ToListAsync(ct));

    public async Task<IReadOnlyList<Funcion>> ListarParaCambiarAsync(CancellationToken ct)
    {
        await db.BloquearEmpresaAsync(ct);
        return await ListarAsync(ct);
    }

    public async Task<int> ContarPersonasAsync(Guid funcionId, CancellationToken ct)
    {
        await db.Transaccion.IniciarAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM nucleo.funciones WHERE id = {funcionId} FOR UPDATE", ct);
        return await db.FuncionesDeMembresia.CountAsync(f => f.FuncionId == funcionId, ct);
    }

    public void Quitar(Funcion funcion) => db.Funciones.Remove(funcion);

    public void Agregar(Funcion funcion) => db.Funciones.Add(funcion);
}
