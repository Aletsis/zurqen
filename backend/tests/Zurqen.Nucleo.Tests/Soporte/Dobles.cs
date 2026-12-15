using Zurqen.Nucleo.Aplicacion.Comun;
using Zurqen.Nucleo.Aplicacion.Series;
using Zurqen.Nucleo.Dominio.Comun;
using Zurqen.Nucleo.Dominio.Series;

namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>Repositorio en memoria para probar casos de uso sin base de datos.</summary>
internal sealed class SeriesEnMemoria : ISeriesRepositorio
{
    public List<Serie> Guardadas { get; } = [];

    public Task<Serie?> ObtenerAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Guardadas.SingleOrDefault(s => s.Id == id));

    public Task<bool> ExisteAsync(TipoDocumento tipoDocumento, Prefijo prefijo, CancellationToken ct) =>
        Task.FromResult(Guardadas.Any(s => s.TipoDocumento == tipoDocumento && s.Prefijo == prefijo));

    public Task<IReadOnlyList<Serie>> ListarAsync(SolicitudDePagina pagina, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Serie>>(Guardadas
            .Where(s => pagina.DespuesDe is not { } d || s.Id.CompareTo(d) > 0)
            .OrderBy(s => s.Id)
            .Take(pagina.CantidadALeer)
            .ToList());

    public void Agregar(Serie serie) => Guardadas.Add(serie);
}

/// <summary>Unidad de trabajo que regresa el resultado que se le indique.</summary>
internal sealed class UnidadDeTrabajoFalsa(Resultado? resultado = null) : IUnidadDeTrabajo
{
    public int Guardados { get; private set; }

    public Task<Resultado> GuardarCambiosAsync(CancellationToken ct)
    {
        Guardados++;
        return Task.FromResult(resultado ?? Resultado.Exito());
    }
}
