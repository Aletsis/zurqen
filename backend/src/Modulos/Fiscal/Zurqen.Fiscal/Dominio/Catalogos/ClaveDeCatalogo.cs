using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Fiscal.Dominio.Catalogos;

/// <summary>
/// Una fila de un catálogo del SAT (RF-FIS-01). Es global: no es de ninguna empresa (S2, D3). Solo la escribe la
/// importación; si el SAT la cambia en una versión nueva, se actualiza, y si deja de publicarla se conserva.
/// </summary>
public sealed class ClaveDeCatalogo : Entidad, IConBusqueda
{
    private ClaveDeCatalogo(
        CatalogoSat catalogo,
        string identidad,
        string clave,
        string descripcion,
        string busqueda,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        Dictionary<string, string> atributos,
        DateTimeOffset actualizadaEn)
    {
        Catalogo = catalogo;
        Identidad = identidad;
        Clave = clave;
        Descripcion = descripcion;
        Busqueda = busqueda;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
        Atributos = atributos;
        ActualizadaEn = actualizadaEn;
    }

    public CatalogoSat Catalogo { get; private set; }

    /// <summary>
    /// Lo que distingue a la fila dentro de su catálogo: la clave, salvo en los catálogos donde la clave se repite
    /// (<see cref="CatalogoSat.TasaOCuota"/> y <see cref="CatalogoSat.Estado"/>).
    /// </summary>
    public string Identidad { get; private set; }

    public string Clave { get; private set; }

    public string Descripcion { get; private set; }

    /// <summary>Clave, descripción y palabras similares, normalizadas con <see cref="TextoDeBusqueda"/>.</summary>
    public string Busqueda { get; private set; }

    public DateOnly VigenteDesde { get; private set; }

    public DateOnly? VigenteHasta { get; private set; }

    public Dictionary<string, string> Atributos { get; private set; }

    /// <summary>Cuándo la creó o la cambió la última importación.</summary>
    public DateTimeOffset ActualizadaEn { get; private set; }

    public static ClaveDeCatalogo Crear(CatalogoSat catalogo, ClaveLeida leida, DateTimeOffset ahora) =>
        new(
            catalogo,
            leida.Identidad,
            leida.Clave,
            leida.Descripcion,
            leida.Busqueda,
            leida.VigenteDesde,
            leida.VigenteHasta,
            new Dictionary<string, string>(leida.Atributos),
            ahora);

    /// <summary>Toma lo que trae la versión nueva del SAT; false si no cambió nada.</summary>
    public bool Actualizar(ClaveLeida leida, DateTimeOffset ahora)
    {
        if (Clave == leida.Clave
            && Descripcion == leida.Descripcion
            && Busqueda == leida.Busqueda
            && VigenteDesde == leida.VigenteDesde
            && VigenteHasta == leida.VigenteHasta
            && MismosAtributos(leida.Atributos))
        {
            return false;
        }

        Clave = leida.Clave;
        Descripcion = leida.Descripcion;
        Busqueda = leida.Busqueda;
        VigenteDesde = leida.VigenteDesde;
        VigenteHasta = leida.VigenteHasta;
        Atributos = new Dictionary<string, string>(leida.Atributos);
        ActualizadaEn = ahora;
        return true;
    }

    public ClaveSat AClaveSat() => new(Clave, Descripcion, VigenteDesde, VigenteHasta, Atributos);

    private bool MismosAtributos(IReadOnlyDictionary<string, string> otros) =>
        Atributos.Count == otros.Count
        && Atributos.All(par => otros.TryGetValue(par.Key, out var valor) && valor == par.Value);
}
