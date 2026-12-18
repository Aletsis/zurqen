using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Fiscal.Dominio.Catalogos;

/// <summary>Lo ya leído del libro que necesitan otros catálogos (los nombres de los estados de México).</summary>
internal sealed class LecturaDelLibro
{
    private readonly Dictionary<string, string> estados = new(StringComparer.Ordinal);

    public void Recordar(CatalogoLeido leido)
    {
        if (leido.Catalogo != CatalogoSat.Estado)
        {
            return;
        }

        foreach (var estado in leido.Claves.Where(c => c.Atributos.GetValueOrDefault("pais") == "MEX"))
        {
            estados[estado.Clave] = estado.Descripcion;
        }
    }

    public string NombreDeEstado(string clave) => estados.GetValueOrDefault(clave, clave);
}

/// <summary>
/// Interpreta las hojas del <c>catCFDI.xls</c> del SAT (RF-FIS-01). Cada hoja empieza con un título, un bloque de
/// versión ("Versión CFDI", "Versión catálogo", "Revisión catálogo"…), la fila de encabezados y, en algunos catálogos,
/// una segunda fila de encabezados debajo (por ejemplo "Física" y "Moral"). Las posiciones cambian entre hojas y
/// entre versiones del archivo, así que todo se ubica por texto.
/// </summary>
public static class InterpreteDeCatalogos
{
    private const string CampoArchivo = "archivo";

    /// <summary>Si el lector debe entregar la hoja; las demás (colonias, pedimentos…) no se cargan en memoria.</summary>
    public static bool EsHojaDeInteres(string nombre) => DefinicionesDeCatalogos.EsHojaDeInteres(nombre);

    /// <summary>Todos los catálogos de la V1, o un error de validación que dice qué hoja y qué fila no se entienden.</summary>
    public static Resultado<IReadOnlyList<CatalogoLeido>> Interpretar(IReadOnlyList<HojaDeCalculo> hojas)
    {
        var lectura = new LecturaDelLibro();
        var catalogos = new List<CatalogoLeido>();
        foreach (var definicion in DefinicionesDeCatalogos.Todas)
        {
            var suyas = hojas.Where(h => definicion.EsSuHoja(h.Nombre)).OrderBy(h => h.Nombre, StringComparer.Ordinal)
                .ToList();
            if (suyas.Count == 0)
            {
                return ErrorDeValidacion.EnCampo(CampoArchivo,
                    $"El archivo no tiene la hoja {definicion.Hoja}. ¿Es el catCFDI del Anexo 20 que publica el SAT?");
            }

            try
            {
                var leido = Leer(definicion, suyas, lectura);
                lectura.Recordar(leido);
                catalogos.Add(leido);
            }
            catch (FormatoDelArchivoException e)
            {
                return ErrorDeValidacion.EnCampo(CampoArchivo, e.Message);
            }
        }

        return catalogos;
    }

    private static CatalogoLeido Leer(DefinicionDeCatalogo definicion, List<HojaDeCalculo> hojas, LecturaDelLibro lectura)
    {
        VersionDelSat? version = null;
        var claves = new List<ClaveLeida>();
        var identidades = new HashSet<string>(StringComparer.Ordinal);
        foreach (var hoja in hojas)
        {
            var (versionDeLaHoja, despuesDeLaVersion) = LeerVersion(hoja);
            version ??= versionDeLaHoja;
            var (columnas, primeraDeDatos) = LeerEncabezados(hoja, definicion.Encabezado, despuesDeLaVersion);
            for (var i = primeraDeDatos; i < hoja.Filas.Count; i++)
            {
                var celdas = hoja.Filas[i];
                if (EsFilaVacia(celdas) || EsAvisoDeContinuacion(celdas))
                {
                    continue;
                }

                var fila = new FilaDeCatalogo(hoja.Nombre, i + 1, celdas, columnas);
                // Sin patrón "is not { } contenido": Stryker.NET no puede mutar esa condición sin dejar la variable sin
                // asignar, y entonces descarta todos los mutantes del método.
                var contenido = definicion.Leer(fila, lectura);
                if (contenido is null)
                {
                    continue;
                }

                var identidad = contenido.Identidad ?? contenido.Clave;
                if (!identidades.Add(identidad))
                {
                    throw new FormatoDelArchivoException(
                        $"La clave {identidad} aparece dos veces en {definicion.Hoja} ({fila.Ubicacion}).");
                }

                claves.Add(new ClaveLeida(
                    identidad,
                    contenido.Clave,
                    contenido.Descripcion,
                    TextoDeBusqueda.Normalizar($"{contenido.Clave} {contenido.Descripcion} {contenido.TextoExtra}"),
                    fila.FechaDe("inicio", "vigencia") ?? versionDeLaHoja.VigenteDesde
                        ?? throw new FormatoDelArchivoException($"Falta la fecha de inicio de vigencia en la {fila.Ubicacion}."),
                    fila.FechaDe("fin", "vigencia"),
                    contenido.Atributos));
            }
        }

        return new CatalogoLeido(definicion.Catalogo, version!, claves);
    }

    /// <summary>El bloque de versión: la fila que empieza con "Versión CFDI" y la de valores debajo.</summary>
    private static (VersionDelSat Version, int Siguiente) LeerVersion(HojaDeCalculo hoja)
    {
        for (var i = 0; i + 1 < hoja.Filas.Count; i++)
        {
            var nombres = hoja.Filas[i].Select(c => TextoDeBusqueda.Normalizar(FilaDeCatalogo.ComoTexto(c))).ToList();
            if (nombres.FirstOrDefault(n => n.Length > 0) != "version cfdi")
            {
                continue;
            }

            var valores = hoja.Filas[i + 1];
            object? Valor(string nombre) => nombres.IndexOf(nombre) is var j and >= 0 && j < valores.Length ? valores[j] : null;
            var ubicacion = $"hoja {hoja.Nombre}, fila {i + 2}";
            var version = new VersionDelSat(
                FilaDeCatalogo.ComoTexto(Valor("version catalogo"))
                    ?? throw new FormatoDelArchivoException($"Falta la versión del catálogo en la {ubicacion}."),
                FilaDeCatalogo.ComoTexto(Valor("revision catalogo")) ?? "0",
                FilaDeCatalogo.Fecha(Valor("fecha publicacion de catalogo"), ubicacion),
                FilaDeCatalogo.Fecha(Valor("fecha inicio de vigencia del catalogo"), ubicacion));
            return (version, i + 2);
        }

        throw new FormatoDelArchivoException($"La hoja {hoja.Nombre} no tiene el bloque de versión del SAT.");
    }

    /// <summary>
    /// Los nombres de las columnas (con la segunda fila de encabezados encima de la primera donde la hay) y la primera
    /// fila de datos. Un nombre repetido lleva <c>#2</c>, <c>#3</c>…
    /// </summary>
    private static (Dictionary<string, int> Columnas, int PrimeraDeDatos) LeerEncabezados(
        HojaDeCalculo hoja, string encabezado, int desde)
    {
        for (var i = desde; i < hoja.Filas.Count; i++)
        {
            var principal = hoja.Filas[i];
            if (!principal.Any(c => TextoDeBusqueda.Normalizar(FilaDeCatalogo.ComoTexto(c)) == encabezado))
            {
                continue;
            }

            var siguiente = i + 1 < hoja.Filas.Count ? hoja.Filas[i + 1] : [];
            var haySegunda = !EsFilaVacia(siguiente) && FilaDeCatalogo.ComoTexto(siguiente.ElementAtOrDefault(0)) is null;
            var columnas = new Dictionary<string, int>(StringComparer.Ordinal);
            var ancho = Math.Max(principal.Length, haySegunda ? siguiente.Length : 0);
            for (var j = 0; j < ancho; j++)
            {
                var abajo = haySegunda ? FilaDeCatalogo.ComoTexto(siguiente.ElementAtOrDefault(j)) : null;
                var nombre = TextoDeBusqueda.Normalizar(abajo ?? FilaDeCatalogo.ComoTexto(principal.ElementAtOrDefault(j)));
                if (nombre.Length == 0)
                {
                    continue;
                }

                var unico = nombre;
                for (var n = 2; columnas.ContainsKey(unico); n++)
                {
                    unico = $"{nombre}#{n}";
                }

                columnas[unico] = j;
            }

            return (columnas, haySegunda ? i + 2 : i + 1);
        }

        throw new FormatoDelArchivoException($"La hoja {hoja.Nombre} no tiene la fila de encabezados ({encabezado}).");
    }

    private static bool EsFilaVacia(object?[] celdas) => celdas.All(c => FilaDeCatalogo.ComoTexto(c) is null);

    /// <summary>"Continúa en c_CodigoPostal_2": nota del SAT al final de una hoja partida.</summary>
    private static bool EsAvisoDeContinuacion(object?[] celdas) =>
        celdas.Select(FilaDeCatalogo.ComoTexto).FirstOrDefault(t => t is not null) is { } texto
        && TextoDeBusqueda.Normalizar(texto).StartsWith("continua en", StringComparison.Ordinal);
}
