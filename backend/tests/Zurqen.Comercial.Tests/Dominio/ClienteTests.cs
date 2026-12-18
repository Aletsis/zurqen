using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Comercial.Tests.Soporte;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Comercial.Tests.Dominio;

/// <summary>RF-COM-01: los datos fiscales y de contacto de un cliente.</summary>
public sealed class ClienteTests
{
    private static Resultado<DatosDeCliente> Datos(
        string? rfc = "ABC010101AB1",
        string? nombre = "ACEROS DEL NORTE",
        string? regimen = "601",
        string? cp = "64000",
        string? uso = "G03",
        string? correo = null,
        string? telefono = null) =>
        DatosDeCliente.Crear(rfc, nombre, regimen, cp, uso, correo, telefono);

    private static string ErrorUnico(ErrorDeValidacion? error, string campo)
    {
        Assert.NotNull(error);
        Assert.Equal([campo], error.Errores.Keys);
        return Assert.Single(error.Errores[campo]);
    }

    private static string ErrorUnico(Resultado<DatosDeCliente> datos, string campo) =>
        ErrorUnico(Assert.IsType<ErrorDeValidacion>(datos.Error), campo);

    [Fact]
    public void Los_datos_se_limpian()
    {
        var datos = Datos(
            " abc010101ab1 ", "  Aceros del Norte ", " 601 ", " 64000 ", " g03 ", " Pagos@Aceros.MX ", "+52 (81) 1234-56.78").Valor;

        Assert.Equal(
            ("ABC010101AB1", "Aceros del Norte", "601", "64000", "G03", "pagos@aceros.mx", "8112345678"),
            (datos.Rfc.Valor, datos.NombreFiscal, datos.RegimenFiscal, datos.CodigoPostal, datos.UsoCfdi,
                datos.Correo!.Valor, datos.Telefono));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("  ", " - ")]
    public void El_correo_y_el_telefono_son_opcionales(string? correo, string? telefono)
    {
        var datos = Datos(correo: correo, telefono: telefono).Valor;

        Assert.Null(datos.Correo);
        Assert.Null(datos.Telefono);
    }

    [Fact]
    public void Los_errores_de_forma_salen_juntos_por_campo()
    {
        var error = Assert.IsType<ErrorDeValidacion>(Datos(null, null, null, null, null, "x", "1").Error);

        Assert.Equal(
            ["rfc", "nombreFiscal", "regimenFiscal", "codigoPostal", "usoCfdi", "correo", "telefono"],
            error.Errores.Keys);
    }

    [Fact]
    public void El_nombre_fiscal_es_obligatorio_y_admite_hasta_300_caracteres()
    {
        const string mensaje = "El nombre fiscal es obligatorio y admite hasta 300 caracteres.";

        Assert.True(Datos(nombre: new string('A', 300)).EsExito);
        Assert.Equal(mensaje, ErrorUnico(Datos(nombre: new string('A', 301)), "nombreFiscal"));
        Assert.Equal(mensaje, ErrorUnico(Datos(nombre: "  "), "nombreFiscal"));
    }

    [Theory]
    [InlineData("G03", true)]
    [InlineData("CP01", true)]
    [InlineData("G0", false)]
    [InlineData("CP011", false)]
    [InlineData("G-3", false)]
    public void El_uso_de_cfdi_tiene_la_forma_de_una_clave(string uso, bool valido)
    {
        var datos = Datos(uso: uso);

        Assert.Equal(valido, datos.EsExito);
        if (!valido)
        {
            Assert.Equal(
                "El uso de CFDI es la clave del catálogo del SAT, por ejemplo G03.", ErrorUnico(datos, "usoCfdi"));
        }
    }

    [Theory]
    [InlineData("812345678")]
    [InlineData("81234567890")]
    [InlineData("81234567ab")]
    [InlineData("528112345678")]
    public void El_telefono_tiene_10_digitos(string telefono) =>
        Assert.Equal("El teléfono debe tener 10 dígitos.", ErrorUnico(Datos(telefono: telefono), "telefono"));

    [Fact]
    public void Un_cliente_extranjero_todavia_no_se_admite() =>
        Assert.Equal(
            "El RFC XEXX010101000 es de clientes extranjeros, que todavía no se pueden facturar aquí.",
            ErrorUnico(Datos(Rfc.Extranjero, regimen: "616", uso: "S01"), "rfc"));

    [Fact]
    public void El_regimen_y_el_uso_aplican_al_tipo_de_persona_del_rfc()
    {
        var cp = Claves.CodigoPostal("64000");
        var moral = Datos().Valor;
        var fisica = Datos("ABCD010101AB1", regimen: "612", uso: "D01").Valor;

        Assert.Null(moral.RevisarEnCatalogos(Claves.Regimen601, cp, Claves.UsoG03));
        Assert.Null(fisica.RevisarEnCatalogos(Claves.Regimen612, cp, Claves.UsoD01));
        Assert.Equal(
            "El uso D01 (Honorarios médicos) no aplica a una persona moral, que es lo que indica el RFC.",
            ErrorUnico(Datos(uso: "D01").Valor.RevisarEnCatalogos(Claves.Regimen601, cp, Claves.UsoD01), "usoCfdi"));
        Assert.Equal(
            "El uso X01 (Solo morales) no aplica a una persona física, que es lo que indica el RFC.",
            ErrorUnico(
                fisica.RevisarEnCatalogos(
                    Claves.Regimen612,
                    cp,
                    Claves.UsoG03 with
                    {
                        Clave = "X01",
                        Descripcion = "Solo morales",
                        Atributos = new Dictionary<string, string> { ["moral"] = "true" },
                    }),
                "usoCfdi"));
        Assert.Equal(
            "El régimen 612 (Actividades Empresariales) no aplica a una persona moral, que es lo que indica el RFC.",
            ErrorUnico(moral.RevisarEnCatalogos(Claves.Regimen612, cp, Claves.UsoG03), "regimenFiscal"));
    }

    [Fact]
    public void Las_claves_que_no_estan_vigentes_salen_juntas()
    {
        var error = Datos().Valor.RevisarEnCatalogos(null, null, null)!;

        Assert.Equal(["regimenFiscal", "codigoPostal", "usoCfdi"], error.Errores.Keys);
        Assert.Equal(["El uso de CFDI G03 no está vigente en el catálogo del SAT."], error.Errores["usoCfdi"]);
    }

    [Fact]
    public void El_publico_en_general_lleva_el_regimen_616_y_el_uso_S01()
    {
        ClaveSat cp = Claves.CodigoPostal("64000");

        Assert.Null(Datos(Rfc.PublicoEnGeneral, "PUBLICO EN GENERAL", "616", uso: "S01").Valor
            .RevisarEnCatalogos(Claves.Regimen616, cp, Claves.UsoS01));
        var error = Datos(Rfc.PublicoEnGeneral, "PUBLICO EN GENERAL", "612", uso: "G03").Valor
            .RevisarEnCatalogos(Claves.Regimen612, null, Claves.UsoG03)!;
        Assert.Equal(["regimenFiscal", "codigoPostal", "usoCfdi"], error.Errores.Keys);
        Assert.Equal(["El público en general lleva el régimen 616."], error.Errores["regimenFiscal"]);
        Assert.Equal(["El público en general lleva el uso de CFDI S01."], error.Errores["usoCfdi"]);
    }

    [Fact]
    public void Un_cliente_nuevo_esta_activo_y_se_busca_sin_acentos()
    {
        var cliente = Cliente.Crear(Datos(nombre: "Señales y Construcción", correo: "a@b.mx", telefono: "8112345678").Valor);

        Assert.True(cliente.Activo);
        Assert.Equal("abc010101ab1 senales y construccion", cliente.Busqueda);
        Assert.Equal(
            ("ABC010101AB1", "Señales y Construcción", "601", "64000", "G03", "a@b.mx", "8112345678"),
            (cliente.Rfc.Valor, cliente.NombreFiscal, cliente.RegimenFiscal, cliente.CodigoPostal, cliente.UsoCfdi,
                cliente.Correo!.Valor, cliente.Telefono));
    }

    [Fact]
    public void Editar_regresa_si_algo_cambio()
    {
        var cliente = Crear.Cliente();

        Assert.False(cliente.Editar(Datos().Valor));
        Assert.True(cliente.Editar(Datos("XYZ010101AB1", "Aceros del Sur").Valor));
        Assert.Equal("xyz010101ab1 aceros del sur", cliente.Busqueda);
        Assert.True(cliente.Editar(Datos("XYZ010101AB1", "Aceros del Sur", telefono: "8112345678").Valor));
        Assert.Equal("8112345678", cliente.Telefono);
    }

    [Fact]
    public void Desactivar_es_una_baja_logica()
    {
        var cliente = Crear.Cliente();

        cliente.Desactivar();

        Assert.False(cliente.Activo);
        Assert.Equal("ABC010101AB1", cliente.Rfc.Valor);
    }
}
