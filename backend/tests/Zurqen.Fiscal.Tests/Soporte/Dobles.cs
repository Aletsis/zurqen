using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Aplicacion.Catalogos;
using Zurqen.Fiscal.Dominio.Catalogos;

namespace Zurqen.Fiscal.Tests.Soporte;

/// <summary>Libro en memoria: entrega las hojas del extracto (o las que se le den) o un error.</summary>
internal sealed class LibroEnMemoria(IReadOnlyList<HojaDeCalculo>? hojas = null, Error? error = null) : ILibroDeCatalogos
{
    public List<string> HojasPedidas { get; } = [];

    public string? RutaLeida { get; private set; }

    public static IReadOnlyList<HojaDeCalculo> DelExtracto() =>
        ExtractoDelSat.Hojas.Select(h => new HojaDeCalculo(h.Hoja, h.Filas)).ToList();

    public Task<Resultado<IReadOnlyList<HojaDeCalculo>>> LeerAsync(
        string ruta, Func<string, bool> incluir, CancellationToken ct)
    {
        RutaLeida = ruta;
        if (error is not null)
        {
            return Task.FromResult<Resultado<IReadOnlyList<HojaDeCalculo>>>(error);
        }

        var todas = hojas ?? DelExtracto();
        HojasPedidas.AddRange(todas.Select(h => h.Nombre).Where(incluir));
        return Task.FromResult<Resultado<IReadOnlyList<HojaDeCalculo>>>(todas.Where(h => incluir(h.Nombre)).ToList());
    }
}

/// <summary>Almacén en memoria: conserva las filas entre importaciones, como la base.</summary>
internal sealed class AlmacenEnMemoria : IAlmacenDeCatalogos
{
    public List<ClaveDeCatalogo> Claves { get; } = [];

    public List<ImportacionDeCatalogo> Importaciones { get; } = [];

    public Task<IReadOnlyList<ClaveDeCatalogo>> ClavesAsync(CatalogoSat catalogo, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ClaveDeCatalogo>>(Claves.Where(c => c.Catalogo == catalogo).ToList());

    public Task GuardarAsync(IReadOnlyList<ClaveDeCatalogo> nuevas, ImportacionDeCatalogo importacion, CancellationToken ct)
    {
        Claves.AddRange(nuevas);
        Importaciones.Add(importacion);
        return Task.CompletedTask;
    }
}

/// <summary>Reloj fijo.</summary>
internal sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => ahora;
}
