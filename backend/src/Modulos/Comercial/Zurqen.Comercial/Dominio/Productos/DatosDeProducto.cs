using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Comercial.Dominio.Productos;

/// <summary>
/// Lo que se captura de un producto o servicio (RF-COM-03), con los límites del concepto en el CFDI 4.0.
/// <see cref="Crear"/> revisa la forma, y <see cref="RevisarEnCatalogos"/>, que las claves estén vigentes.
/// </summary>
public sealed record DatosDeProducto
{
    public const int LongitudMaximaDeDescripcion = 1000;
    public const int LongitudMaximaDeNumeroIdentificacion = 100;
    public const int LongitudDeClaveProdServ = 8;
    public const int LongitudMaximaDeClaveUnidad = 3;
    public const int EnterosDelPrecio = 12;
    public const int DecimalesDelPrecio = 6;

    /// <summary>"Sí objeto de impuesto": el único con que se desglosan los impuestos de la V1.</summary>
    public const string ConImpuestos = "02";

    private DatosDeProducto(
        string descripcion,
        string? numeroIdentificacion,
        string claveProdServ,
        string claveUnidad,
        decimal precioUnitario,
        string objetoImp,
        IvaPorDefecto? iva)
    {
        Descripcion = descripcion;
        NumeroIdentificacion = numeroIdentificacion;
        ClaveProdServ = claveProdServ;
        ClaveUnidad = claveUnidad;
        PrecioUnitario = precioUnitario;
        ObjetoImp = objetoImp;
        Iva = iva;
    }

    public string Descripcion { get; }

    /// <summary>El código con que lo maneja la empresa. Puede repetirse.</summary>
    public string? NumeroIdentificacion { get; }

    public string ClaveProdServ { get; }

    public string ClaveUnidad { get; }

    /// <summary>En pesos, antes de impuestos. El SAT no admite conceptos en cero.</summary>
    public decimal PrecioUnitario { get; }

    public string ObjetoImp { get; }

    /// <summary>Tiene valor solo si <see cref="ObjetoImp"/> es <see cref="ConImpuestos"/>.</summary>
    public IvaPorDefecto? Iva { get; }

    /// <param name="precioUnitario">Como texto; admite comas de miles (<see cref="MontoEnTexto"/>).</param>
    public static Resultado<DatosDeProducto> Crear(
        string? descripcion,
        string? numeroIdentificacion,
        string? claveProdServ,
        string? claveUnidad,
        string? precioUnitario,
        string? objetoImp,
        IvaPorDefecto? iva)
    {
        var texto = descripcion?.Trim() ?? string.Empty;
        var numero = string.IsNullOrWhiteSpace(numeroIdentificacion) ? null : numeroIdentificacion.Trim();
        var prodServ = claveProdServ?.Trim() ?? string.Empty;
        var unidad = claveUnidad?.Trim().ToUpperInvariant() ?? string.Empty;
        var precio = MontoEnTexto.Leer(precioUnitario, EnterosDelPrecio, DecimalesDelPrecio);
        var objeto = objetoImp?.Trim() ?? string.Empty;

        return ErrorDeValidacion.Unir(
            RevisarDescripcion(texto),
            RevisarNumero(numero),
            prodServ.Length != LongitudDeClaveProdServ || !prodServ.All(char.IsAsciiDigit)
                ? ErrorDeValidacion.EnCampo(
                    "claveProdServ", "Elige la clave del SAT del producto o servicio: son 8 dígitos, por ejemplo 43211503.")
                : null,
            unidad.Length is 0 or > LongitudMaximaDeClaveUnidad || !unidad.All(char.IsAsciiLetterOrDigit)
                ? ErrorDeValidacion.EnCampo(
                    "claveUnidad", "Elige la clave de unidad del SAT, por ejemplo H87 (pieza) o E48 (servicio).")
                : null,
            precio is > 0
                ? null
                : ErrorDeValidacion.EnCampo(
                    "precioUnitario",
                    "El precio debe ser mayor que cero, con hasta 12 enteros y 6 decimales, por ejemplo 1,234.50."),
            RevisarObjeto(objeto),
            RevisarIva(objeto, iva)) is { } error
            ? error
            : new DatosDeProducto(texto, numero, prodServ, unidad, precio!.Value, objeto, iva);
    }

    /// <summary>
    /// null si las claves están vigentes. Recibe lo que encontró en cada catálogo (null: no existe o no está vigente).
    /// </summary>
    /// <param name="tasas">Las filas de <c>c_TasaOCuota</c> con la tasa del IVA; no se usan si no lleva o es exento.</param>
    public ErrorDeValidacion? RevisarEnCatalogos(
        ClaveSat? prodServ, ClaveSat? unidad, ClaveSat? objeto, IReadOnlyList<ClaveSat> tasas) =>
        ErrorDeValidacion.Unir(
            prodServ is null
                ? ErrorDeValidacion.EnCampo(
                    "claveProdServ", $"La clave {ClaveProdServ} no está vigente en el catálogo del SAT.")
                : null,
            unidad is null
                ? ErrorDeValidacion.EnCampo(
                    "claveUnidad", $"La unidad {ClaveUnidad} no está vigente en el catálogo del SAT.")
                : null,
            objeto is null
                ? ErrorDeValidacion.EnCampo(
                    "objetoImp", $"El objeto de impuesto {ObjetoImp} no está vigente en el catálogo del SAT.")
                : null,
            Iva?.ClaveDeTasa() is not null && !tasas.Any(ReglasDeIva.EsTrasladoDeIva)
                ? ErrorDeValidacion.EnCampo("iva", "Esa tasa de IVA no está vigente en el catálogo del SAT.")
                : null);

    private static ErrorDeValidacion? RevisarDescripcion(string descripcion) =>
        descripcion.Length is 0 or > LongitudMaximaDeDescripcion
            ? ErrorDeValidacion.EnCampo("descripcion", "La descripción es obligatoria y admite hasta 1000 caracteres.")
            : SinBarra("descripcion", descripcion);

    private static ErrorDeValidacion? RevisarNumero(string? numero) =>
        numero?.Length > LongitudMaximaDeNumeroIdentificacion
            ? ErrorDeValidacion.EnCampo(
                "numeroIdentificacion", "El número de identificación admite hasta 100 caracteres.")
            : SinBarra("numeroIdentificacion", numero);

    /// <summary>El SAT separa con | los datos de la cadena original, y no lo admite dentro de ellos.</summary>
    private static ErrorDeValidacion? SinBarra(string campo, string? texto) =>
        texto?.Contains('|') == true
            ? ErrorDeValidacion.EnCampo(campo, "El SAT no admite el carácter | en las facturas. Quítalo.")
            : null;

    private static ErrorDeValidacion? RevisarObjeto(string objeto) =>
        objeto switch
        {
            "01" or ConImpuestos or "03" or "04" => null,
            "05" or "06" or "07" or "08" => ErrorDeValidacion.EnCampo(
                "objetoImp", $"El objeto de impuesto {objeto} es de casos especiales de IVA e IEPS, que todavía no se manejan aquí."),
            _ => ErrorDeValidacion.EnCampo(
                "objetoImp", "Elige el objeto de impuesto del catálogo del SAT, por ejemplo 02."),
        };

    private static ErrorDeValidacion? RevisarIva(string objeto, IvaPorDefecto? iva) =>
        (objeto == ConImpuestos, iva) switch
        {
            (true, null) => ErrorDeValidacion.EnCampo("iva", "Elige el IVA: es objeto de impuesto."),
            (false, not null) => ErrorDeValidacion.EnCampo(
                "iva", "Solo lleva IVA si el objeto de impuesto es 02 (sí objeto de impuesto)."),
            _ => null,
        };
}
