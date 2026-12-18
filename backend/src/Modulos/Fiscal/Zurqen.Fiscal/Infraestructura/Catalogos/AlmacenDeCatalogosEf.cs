using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Fiscal.Aplicacion.Catalogos;
using Zurqen.Fiscal.Dominio.Catalogos;
using Zurqen.Fiscal.Infraestructura.Datos;

namespace Zurqen.Fiscal.Infraestructura.Catalogos;

/// <summary>
/// Conexión de la importación (<c>ConnectionStrings:CatalogosSat</c>), con el rol <c>zurqen_catalogos</c>. Solo la
/// necesita el comando <c>importar-catalogos</c>: la API y el Worker arrancan sin ella.
/// </summary>
public sealed record ConexionDeCatalogos(string? ConnectionString)
{
    public const string Nombre = "CatalogosSat";
}

/// <summary>
/// Guarda los catálogos con un contexto propio sobre <see cref="ConexionDeCatalogos"/>, abierto al primer uso. Después
/// de guardar un catálogo suelta sus filas, para no tener en memoria los demás mientras se importan.
/// </summary>
public sealed class AlmacenDeCatalogosEf(ConexionDeCatalogos conexion) : IAlmacenDeCatalogos, IAsyncDisposable
{
    private FiscalDbContext? db;

    public async Task<IReadOnlyList<ClaveDeCatalogo>> ClavesAsync(CatalogoSat catalogo, CancellationToken ct) =>
        await Contexto().Claves.Where(c => c.Catalogo == catalogo).ToListAsync(ct);

    public async Task GuardarAsync(
        IReadOnlyList<ClaveDeCatalogo> nuevas, ImportacionDeCatalogo importacion, CancellationToken ct)
    {
        var contexto = Contexto();
        contexto.Claves.AddRange(nuevas);
        contexto.Importaciones.Add(importacion);
        await contexto.SaveChangesAsync(ct);
        contexto.ChangeTracker.Clear();
    }

    public async ValueTask DisposeAsync()
    {
        if (db is not null)
        {
            await db.DisposeAsync();
        }
    }

    private FiscalDbContext Contexto() =>
        db ??= new FiscalDbContext(FiscalDbContext.Opciones(
            string.IsNullOrWhiteSpace(conexion.ConnectionString)
                ? throw new InvalidOperationException(
                    $"Falta ConnectionStrings:{ConexionDeCatalogos.Nombre}, la conexión con el rol zurqen_catalogos "
                    + "que escribe los catálogos del SAT. En desarrollo, defínela con dotnet user-secrets (ver README).")
                : conexion.ConnectionString));
}
