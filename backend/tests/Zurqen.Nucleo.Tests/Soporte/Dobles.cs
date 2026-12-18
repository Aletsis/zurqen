using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Series;
using Zurqen.Nucleo.Aplicacion.Sucursales;
using Zurqen.Nucleo.Dominio.Series;
using Zurqen.Nucleo.Dominio.Sucursales;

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

/// <summary>Sucursales en memoria; recuerda si se bloquearon los cambios de estado antes de leer.</summary>
internal sealed class SucursalesEnMemoria : ISucursalesRepositorio
{
    public List<Sucursal> Guardadas { get; } = [];

    /// <summary>Si la sucursal que se va a cambiar se leyó ya con el candado puesto.</summary>
    public bool LeidaConBloqueo { get; private set; }

    private bool bloqueadas;

    public Task<Sucursal?> ObtenerAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Guardadas.SingleOrDefault(s => s.Id == id));

    public Task<Sucursal?> ObtenerParaCambiarAsync(Guid id, CancellationToken ct)
    {
        LeidaConBloqueo = bloqueadas;
        return ObtenerAsync(id, ct);
    }

    public Task<IReadOnlyList<Sucursal>> ListarAsync(SolicitudDePagina pagina, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Sucursal>>(Guardadas
            .Where(s => pagina.DespuesDe is not { } d || s.Id.CompareTo(d) > 0)
            .OrderBy(s => s.Id)
            .Take(pagina.CantidadALeer)
            .ToList());

    public Task<bool> ExisteClaveAsync(string clave, Guid? exceptoId, CancellationToken ct) =>
        Task.FromResult(Guardadas.Any(s => s.Clave == clave && s.Id != exceptoId));

    public Task BloquearEstadosAsync(CancellationToken ct)
    {
        bloqueadas = true;
        return Task.CompletedTask;
    }

    public Task<bool> HayOtraActivaAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Guardadas.Any(s => s.Activa && s.Id != id));

    public void Agregar(Sucursal sucursal) => Guardadas.Add(sucursal);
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
