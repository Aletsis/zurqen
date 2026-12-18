using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>
/// Una petición con dos módulos, como los registra <see cref="ConfiguracionDatos.AgregarContexto{T}"/>: cada uno con su
/// contexto, sobre la misma conexión y la misma transacción (S2, D4). <see cref="Otro"/> hace de Facturación o Comercial.
/// </summary>
internal sealed class PeticionDePrueba : IAsyncDisposable
{
    private readonly NpgsqlConnection conexion = new(BaseDePruebas.ConnectionString);

    public PeticionDePrueba(Guid empresaId)
    {
        Nucleo = Contexto(empresaId);
        Otro = Contexto(empresaId);
        UnidadDeTrabajo = new UnidadDeTrabajoEf(Transaccion);
    }

    public TransaccionCompartida Transaccion { get; } = new();

    public NucleoDbContext Nucleo { get; }

    public NucleoDbContext Otro { get; }

    public UnidadDeTrabajoEf UnidadDeTrabajo { get; }

    public async ValueTask DisposeAsync()
    {
        await Otro.DisposeAsync();
        await Nucleo.DisposeAsync();
        await conexion.DisposeAsync();
    }

    private NucleoDbContext Contexto(Guid empresaId)
    {
        var builder = new DbContextOptionsBuilder<NucleoDbContext>();
        builder.UsarZurqen(conexion, BaseDePruebas.Empresa(empresaId), NucleoDbContext.Esquema, new UsuarioActual());
        return new NucleoDbContext(builder.Options, Transaccion);
    }
}
