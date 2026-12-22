using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Aplicacion.Catalogos;
using Zurqen.Fiscal.Dominio.Catalogos;

namespace Zurqen.Fiscal.Tests.Soporte;

/// <summary>Consulta en memoria que recuerda lo que se le pidió.</summary>
internal sealed class ConsultaEnMemoria(params ClaveDeCatalogo[] claves) : IConsultaDeCatalogos
{
    public (CatalogoSat Catalogo, IReadOnlyList<string> Palabras, DateOnly? VigentesAl, SolicitudDePagina Pagina)? Pedido
    {
        get;
        private set;
    }

    public (CatalogoSat Catalogo, string Clave, DateOnly Fecha)? Obtenida { get; private set; }

    public Task<IReadOnlyList<ClaveDeCatalogo>> ListarAsync(
        CatalogoSat catalogo,
        IReadOnlyList<string> palabras,
        DateOnly? vigentesAl,
        SolicitudDePagina pagina,
        CancellationToken ct)
    {
        Pedido = (catalogo, palabras, vigentesAl, pagina);
        return Task.FromResult<IReadOnlyList<ClaveDeCatalogo>>(claves.Take(pagina.CantidadALeer).ToList());
    }

    public (CatalogoSat Catalogo, string Texto, DateOnly VigentesAl, int Maximo)? Sugerida { get; private set; }

    public Task<IReadOnlyList<ClaveDeCatalogo>> SugerirAsync(
        CatalogoSat catalogo, string texto, DateOnly vigentesAl, int maximo, CancellationToken ct)
    {
        Sugerida = (catalogo, texto, vigentesAl, maximo);
        return Task.FromResult<IReadOnlyList<ClaveDeCatalogo>>(claves);
    }

    public Task<IReadOnlyList<ClaveDeCatalogo>> ObtenerVigentesAsync(
        CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct)
    {
        Obtenida = (catalogo, clave, fecha);
        return Task.FromResult<IReadOnlyList<ClaveDeCatalogo>>(claves.Where(c => c.Clave == clave).ToList());
    }
}
