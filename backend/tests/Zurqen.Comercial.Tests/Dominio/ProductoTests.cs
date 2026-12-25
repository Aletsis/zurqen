using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Comercial.Dominio.Productos;
using Zurqen.Comercial.Tests.Soporte;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Comercial.Tests.Dominio;

/// <summary>RF-COM-03: qué se acepta de un producto o servicio.</summary>
public sealed class ProductoTests
{
    private const string PrecioInvalido =
        "El precio debe ser mayor que cero, con hasta 12 enteros y 6 decimales, por ejemplo 1,234.50.";

    private static Resultado<DatosDeProducto> Datos(
        string? descripcion = "Laptop",
        string? numero = "LAP-01",
        string? prodServ = "43211503",
        string? unidad = "H87",
        string? objeto = "02",
        IvaPorDefecto? iva = IvaPorDefecto.Tasa16,
        RetencionDeIva retencion = RetencionDeIva.Ninguna) =>
        DatosDeProducto.Crear(descripcion, numero, prodServ, unidad, objeto, iva, retencion);

    private static PrecioDeProducto Precio(string texto = "15999.90") => PrecioDeProducto.Crear(texto).Valor;

    /// <summary>El único error, que debe ser de ese campo.</summary>
    private static string? ErrorEn<T>(string campo, Resultado<T> datos)
    {
        if (datos.EsExito)
        {
            return null;
        }

        var (enCampo, mensajes) = Assert.Single(Assert.IsType<ErrorDeValidacion>(datos.Error).Errores);
        Assert.Equal(campo, enCampo);
        return Assert.Single(mensajes);
    }

    [Fact]
    public void Guarda_los_datos_limpios()
    {
        var p = Producto.Crear(Datos(" Laptop de 14\" ", "  LAP-01 ", " 43211503 ", " h87 ", " 02 ").Valor, Precio(" 15,999.905 "));

        Assert.Equal(
            ("Laptop de 14\"", "LAP-01", "43211503", "H87", 15999.905m, "02", IvaPorDefecto.Tasa16, true),
            (p.Descripcion, p.NumeroIdentificacion, p.ClaveProdServ, p.ClaveUnidad, p.PrecioUnitario, p.ObjetoImp,
                p.Iva, p.Activo));
        Assert.Equal("lap-01 laptop de 14\" 43211503", p.Busqueda);
        Assert.Null(Datos(numero: "  ").Valor.NumeroIdentificacion);
    }

    [Fact]
    public void Dice_todo_lo_que_falta_a_la_vez()
    {
        var error = Assert.IsType<ErrorDeValidacion>(
            DatosDeProducto.Crear(null, null, null, null, null, null, RetencionDeIva.Ninguna).Error);

        Assert.Equal(
            ["claveProdServ", "claveUnidad", "descripcion", "objetoImp"], error.Errores.Keys.Order());
    }

    [Theory]
    [InlineData(1000, true)]
    [InlineData(1001, false)]
    [InlineData(0, false)]
    public void La_descripcion_es_obligatoria_y_admite_mil_caracteres(int largo, bool valida) =>
        Assert.Equal(
            valida ? null : "La descripción es obligatoria y admite hasta 1000 caracteres.",
            ErrorEn("descripcion", Datos(new string('a', largo))));

    [Theory]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void El_numero_de_identificacion_admite_cien_caracteres(int largo, bool valido) =>
        Assert.Equal(
            valido ? null : "El número de identificación admite hasta 100 caracteres.",
            ErrorEn("numeroIdentificacion", Datos(numero: new string('1', largo))));

    [Fact]
    public void El_SAT_no_admite_la_barra_vertical()
    {
        const string mensaje = "El SAT no admite el carácter | en las facturas. Quítalo.";

        Assert.Equal(mensaje, ErrorEn("descripcion", Datos("Cable | 2 m")));
        Assert.Equal(mensaje, ErrorEn("numeroIdentificacion", Datos(numero: "A|1")));
    }

    [Theory]
    [InlineData("4321150")]
    [InlineData("432115033")]
    [InlineData("4321150a")]
    [InlineData("")]
    public void La_clave_del_SAT_son_ocho_digitos(string clave) =>
        Assert.Equal(
            "Elige la clave del SAT del producto o servicio: son 8 dígitos, por ejemplo 43211503.",
            ErrorEn("claveProdServ", Datos(prodServ: clave)));

    [Theory]
    [InlineData("E", true)]
    [InlineData("KGM", true)]
    [InlineData("", false)]
    [InlineData("KGMS", false)]
    [InlineData("H-7", false)]
    public void La_unidad_tiene_hasta_tres_letras_o_digitos(string unidad, bool valida) =>
        Assert.Equal(
            valida ? null : "Elige la clave de unidad del SAT, por ejemplo H87 (pieza) o E48 (servicio).",
            ErrorEn("claveUnidad", Datos(unidad: unidad)));

    [Theory]
    [InlineData("0.000001", true)]
    [InlineData("999999999999.999999", true)]
    [InlineData("0", false)]
    [InlineData("-1", false)]
    [InlineData("1,5", false)]
    [InlineData("1000000000000", false)]
    [InlineData("0.0000001", false)]
    [InlineData(null, false)]
    public void El_precio_es_mayor_que_cero_y_cabe_en_numeric_18_6(string? precio, bool valido) =>
        Assert.Equal(valido ? null : PrecioInvalido, ErrorEn("precioUnitario", PrecioDeProducto.Crear(precio)));

    [Theory]
    [InlineData("01")]
    [InlineData("03")]
    [InlineData("04")]
    public void Sin_desglose_no_lleva_iva(string objeto)
    {
        Assert.Empty(Producto.Crear(Datos(objeto: objeto, iva: null).Valor, Precio()).Impuestos);
        Assert.Equal(
            "Solo lleva IVA si el objeto de impuesto es 02 (sí objeto de impuesto).",
            ErrorEn("iva", Datos(objeto: objeto)));
    }

    [Fact]
    public void Si_es_objeto_de_impuesto_el_iva_es_obligatorio() =>
        Assert.Equal("Elige el IVA: es objeto de impuesto.", ErrorEn("iva", Datos(iva: null)));

    [Theory]
    [InlineData(IvaPorDefecto.Tasa16, true)]
    [InlineData(IvaPorDefecto.Tasa8, true)]
    [InlineData(IvaPorDefecto.Tasa0, false)]
    [InlineData(IvaPorDefecto.Exento, false)]
    public void RF_FIS_03_solo_se_retiene_IVA_de_lo_que_lo_lleva(IvaPorDefecto iva, bool valida)
    {
        Assert.Equal(
            valida ? null : "Solo se retiene IVA de lo que lleva IVA de 16 % o de 8 %.",
            ErrorEn("retencionDeIva", Datos(iva: iva, retencion: RetencionDeIva.Autotransporte)));
        Assert.True(Datos(iva: iva).EsExito);
    }

    [Fact]
    public void RF_FIS_03_cambiar_solo_la_retencion_es_un_cambio()
    {
        var producto = Producto.Crear(Datos().Valor, Precio());

        Assert.True(producto.Editar(Datos(retencion: RetencionDeIva.DosTercerasPartes).Valor));
        Assert.Equal(RetencionDeIva.DosTercerasPartes, producto.RetencionDeIva);
        Assert.False(producto.Editar(Datos(retencion: RetencionDeIva.DosTercerasPartes).Valor));
    }

    [Theory]
    [InlineData("05")]
    [InlineData("06")]
    [InlineData("07")]
    [InlineData("08")]
    public void Los_objetos_de_casos_especiales_todavia_no_se_admiten(string objeto) =>
        Assert.Equal(
            $"El objeto de impuesto {objeto} es de casos especiales de IVA e IEPS, que todavía no se manejan aquí.",
            ErrorEn("objetoImp", Datos(objeto: objeto, iva: null)));

    [Theory]
    [InlineData("09")]
    [InlineData("2")]
    [InlineData("")]
    public void Otro_objeto_de_impuesto_no_existe(string objeto) =>
        Assert.Equal(
            "Elige el objeto de impuesto del catálogo del SAT, por ejemplo 02.",
            ErrorEn("objetoImp", Datos(objeto: objeto, iva: null)));

    public static TheoryData<IvaPorDefecto, string, string?, string?> Ivas => new()
    {
        { IvaPorDefecto.Tasa16, "Tasa", "0.16", "0.160000" },
        { IvaPorDefecto.Tasa8, "Tasa", "0.08", "0.080000" },
        { IvaPorDefecto.Tasa0, "Tasa", "0", "0.000000" },
        { IvaPorDefecto.Exento, "Exento", null, null },
    };

    [Theory]
    [MemberData(nameof(Ivas))]
    public void El_iva_se_propone_como_traslado_con_las_claves_del_cfdi(
        IvaPorDefecto iva, string factor, string? tasa, string? clave)
    {
        decimal? esperada = tasa is null ? null : decimal.Parse(tasa, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(
            [new ImpuestoDeProducto(TipoDeImpuesto.Traslado, "002", factor, esperada)],
            Producto.Crear(Datos(iva: iva).Valor, Precio()).Impuestos);
        Assert.Equal(clave, iva.ClaveDeTasa());
    }

    [Fact]
    public void Las_claves_que_no_estan_vigentes_se_dicen_por_campo()
    {
        var error = Datos().Valor.RevisarEnCatalogos(null, null, null, [])!;

        Assert.Equal(
            new Dictionary<string, string>
            {
                ["claveProdServ"] = "La clave 43211503 no está vigente en el catálogo del SAT.",
                ["claveUnidad"] = "La unidad H87 no está vigente en el catálogo del SAT.",
                ["objetoImp"] = "El objeto de impuesto 02 no está vigente en el catálogo del SAT.",
                ["iva"] = "Esa tasa de IVA no está vigente en el catálogo del SAT.",
            },
            error.Errores.ToDictionary(e => e.Key, e => Assert.Single(e.Value)));
    }

    [Theory]
    [InlineData("IVA", true, true)]
    [InlineData("IVA Crédito aplicado del 50%", true, true)]
    [InlineData("IVA", false, false)]
    [InlineData("IEPS", true, false)]
    public void La_tasa_vale_solo_si_el_SAT_la_publica_como_traslado_de_IVA(string impuesto, bool traslado, bool vigente)
    {
        var clave = Claves.Simple("x");
        var filas = new[] { Claves.Tasa("0.080000", "ISR", traslado: false), Claves.Tasa("0.080000", impuesto, traslado) };

        Assert.Equal(
            vigente, Datos(iva: IvaPorDefecto.Tasa8).Valor.RevisarEnCatalogos(clave, clave, clave, filas) is null);
    }

    [Fact]
    public void Una_fila_sin_atributos_no_es_un_traslado_de_iva() =>
        Assert.False(ReglasDeIva.EsTrasladoDeIva(Claves.Simple("0.160000")));

    [Fact]
    public void Exento_y_sin_iva_no_necesitan_una_tasa_vigente()
    {
        var clave = Claves.Simple("x");

        Assert.Null(Datos(iva: IvaPorDefecto.Exento).Valor.RevisarEnCatalogos(clave, clave, clave, []));
        Assert.Null(Datos(objeto: "01", iva: null).Valor.RevisarEnCatalogos(clave, clave, clave, []));
    }

    [Fact]
    public void Editar_dice_si_cambio_algo()
    {
        var producto = Producto.Crear(Datos().Valor, Precio());

        Assert.False(producto.Editar(Datos(" Laptop ").Valor));
        Assert.True(producto.Editar(Datos("Tableta", numero: null).Valor));
        Assert.Equal(
            ("Tableta", "tableta 43211503", 15999.90m),
            (producto.Descripcion, producto.Busqueda, producto.PrecioUnitario));
    }

    [Fact]
    public void Cambiar_el_precio_dice_si_cambio_y_deja_lo_demas()
    {
        var producto = Producto.Crear(Datos().Valor, Precio());

        Assert.False(producto.CambiarPrecio(Precio("15,999.900000")));
        Assert.True(producto.CambiarPrecio(Precio("14,500")));
        Assert.Equal(("Laptop", 14500m), (producto.Descripcion, producto.PrecioUnitario));
    }
}
