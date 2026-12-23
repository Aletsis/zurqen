using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Series;
using Zurqen.Nucleo.Aplicacion.Sucursales;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Dominio.Series;
using Zurqen.Nucleo.Dominio.Sucursales;

namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>Series en memoria; recuerda si se bloquearon los cambios antes de leer y exige una sola predeterminada.</summary>
internal sealed class SeriesEnMemoria : ISeriesRepositorio
{
    public List<Serie> Guardadas { get; } = [];

    /// <summary>Si lo que decide el cambio se leyó ya con el candado puesto.</summary>
    public bool LeidaConBloqueo { get; private set; }

    private bool bloqueadas;

    public Task<Serie?> ObtenerAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Guardadas.SingleOrDefault(s => s.Id == id));

    public Task<Serie?> ObtenerParaCambiarAsync(Guid id, CancellationToken ct)
    {
        LeidaConBloqueo = bloqueadas;
        return ObtenerAsync(id, ct);
    }

    public Task<bool> ExisteAsync(TipoDocumento tipoDocumento, Prefijo prefijo, Guid? exceptoId, CancellationToken ct) =>
        Task.FromResult(Guardadas.Any(s =>
            s.TipoDocumento == tipoDocumento && s.Prefijo == prefijo && s.Id != exceptoId));

    public Task<IReadOnlyList<Serie>> ListarAsync(Guid? sucursalId, SolicitudDePagina pagina, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Serie>>(Guardadas
            .Where(s => sucursalId is null || s.SucursalId == sucursalId)
            .Where(s => pagina.DespuesDe is not { } d || s.Id.CompareTo(d) > 0)
            .OrderBy(s => s.Id)
            .Take(pagina.CantidadALeer)
            .ToList());

    public Task<IReadOnlyList<Serie>> ListarActivasAsync(TipoDocumento tipoDocumento, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Serie>>([.. Guardadas.Where(s => s.TipoDocumento == tipoDocumento && s.Activa)]);

    public Task BloquearCambiosAsync(CancellationToken ct)
    {
        bloqueadas = true;
        return Task.CompletedTask;
    }

    public Task<Serie?> ObtenerPredeterminadaAsync(Guid sucursalId, TipoDocumento tipoDocumento, CancellationToken ct)
    {
        LeidaConBloqueo = bloqueadas;
        return Task.FromResult(Guardadas.SingleOrDefault(s =>
            s.SucursalId == sucursalId && s.TipoDocumento == tipoDocumento && s.Predeterminada));
    }

    public Task<bool> HayOtraActivaAsync(Serie serie, CancellationToken ct) =>
        Task.FromResult(Guardadas.Any(s =>
            s.SucursalId == serie.SucursalId && s.TipoDocumento == serie.TipoDocumento && s.Activa && s.Id != serie.Id));

    public List<Guid> SinMarca { get; } = [];

    public Task QuitarPredeterminadaAsync(Guid id, CancellationToken ct)
    {
        SinMarca.Add(id);
        return Task.CompletedTask;
    }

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

    public Task<IReadOnlyList<Sucursal>> ListarActivasAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Sucursal>>([.. Guardadas.Where(s => s.Activa)]);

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
