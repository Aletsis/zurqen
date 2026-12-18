using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Fiscal.Dominio.Catalogos;

/// <summary>Una hoja del libro del SAT tal como la entrega el lector: filas de celdas (texto, número, fecha o null).</summary>
public sealed record HojaDeCalculo(string Nombre, IReadOnlyList<object?[]> Filas);

/// <summary>El bloque de versión con que el SAT encabeza cada hoja.</summary>
/// <param name="VigenteDesde">"Fecha inicio de vigencia del catálogo": se usa en las filas que no traen la suya.</param>
public sealed record VersionDelSat(string Version, string Revision, DateOnly? PublicadoEl, DateOnly? VigenteDesde);

/// <summary>Una fila de un catálogo ya interpretada, lista para guardarse.</summary>
public sealed record ClaveLeida(
    string Identidad,
    string Clave,
    string Descripcion,
    string Busqueda,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    IReadOnlyDictionary<string, string> Atributos);

/// <summary>Un catálogo completo leído del archivo, con todas sus hojas.</summary>
public sealed record CatalogoLeido(CatalogoSat Catalogo, VersionDelSat Version, IReadOnlyList<ClaveLeida> Claves);

/// <summary>Lo que cada catálogo saca de una fila; la vigencia la lee el intérprete igual para todos.</summary>
/// <param name="Identidad">Solo si la clave se repite dentro del catálogo; si no, la identidad es la clave.</param>
/// <param name="TextoExtra">Más texto para la búsqueda, además de la clave y la descripción.</param>
internal sealed record ContenidoDeFila(
    string Clave,
    string Descripcion,
    IReadOnlyDictionary<string, string> Atributos,
    string? Identidad = null,
    string? TextoExtra = null);
