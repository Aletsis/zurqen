using Microsoft.EntityFrameworkCore;
using Zurqen.Nucleo.Aplicacion.Funciones;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Infraestructura.Funciones;

public sealed class FuncionesRepositorioEf(NucleoDbContext db) : IFuncionesRepositorio
{
    public async Task<IReadOnlyList<Funcion>> ListarAsync(CancellationToken ct) =>
        Funcion.EnOrden(await db.Funciones.ToListAsync(ct));

    public void Agregar(Funcion funcion) => db.Funciones.Add(funcion);
}
