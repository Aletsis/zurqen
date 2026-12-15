using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Nucleo.Datos;
using Zurqen.Nucleo.Series;

namespace Zurqen.Api.Series;

public sealed record SerieDto(Guid Id, TipoDocumento TipoDocumento, string Prefijo, long SiguienteFolio);

public sealed record CrearSerie(TipoDocumento TipoDocumento, string Prefijo);

public static class SeriesEndpoints
{
    public static void MapSeries(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/series").WithTags("Series");

        g.MapGet("/", async (ZurqenDbContext db, CancellationToken ct) =>
            await db.Series
                .OrderBy(s => s.TipoDocumento).ThenBy(s => s.Prefijo)
                .Select(s => new SerieDto(s.Id, s.TipoDocumento, s.Prefijo, s.SiguienteFolio))
                .ToListAsync(ct));

        g.MapPost("/", async (CrearSerie cmd, ZurqenDbContext db, CancellationToken ct) =>
        {
            var prefijo = cmd.Prefijo?.Trim().ToUpperInvariant() ?? string.Empty;
            if (prefijo.Length is 0 or > 25)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["prefijo"] = ["El prefijo es obligatorio y admite hasta 25 caracteres."],
                });
            }

            var serie = new Serie { TipoDocumento = cmd.TipoDocumento, Prefijo = prefijo };
            db.Series.Add(serie);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return Results.Conflict(new { mensaje = $"Ya existe la serie {prefijo} para {cmd.TipoDocumento}." });
            }

            return Results.Created(
                $"/api/v1/series/{serie.Id}",
                new SerieDto(serie.Id, serie.TipoDocumento, serie.Prefijo, serie.SiguienteFolio));
        });
    }
}
