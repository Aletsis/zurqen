using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Comercial.Tests.Soporte;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Comercial.Tests.Dominio;

/// <summary>RF-COM-01: los datos fiscales y de contacto de un cliente.</summary>
public sealed class ClienteTests
{
    private static Resultado<DatosFiscales> Fiscales(
        string? rfc = "ABC010101AB1",
        string? nombre = "ACEROS DEL NORTE",
        string? regimen = "601",
        string? cp = "64000",
        string? uso = "G03",
        DireccionCapturada? domicilio = null,
        bool conDomicilio = true) =>
        DatosFiscales.Crear(
            rfc,
            nombre,
            regimen,
            uso,
            domicilio ?? (conDomicilio ? Crear.Domicilio(cp!) : null),
            cp is null ? null : Claves.CodigoPostal(cp.Trim()));

    private static Resultado<DatosDeCliente> Datos(
        string? nombre = "Aceros", Resultado<DatosFiscales>? fiscales = null, string? correo = null, string? telefono = null) =>
        DatosDeCliente.Crear(nombre, fiscales, correo, telefono);

    private static string ErrorUnico(Error? error, string campo)
    {
        var invalido = Assert.IsType<ErrorDeValidacion>(error);
        Assert.Equal([campo], invalido.Errores.Keys);
        return Assert.Single(invalido.Errores[campo]);
    }

    [Fact]
    public void Los_datos_se_limpian()
    {
        var datos = Datos(
            "  Aceros ",
            Fiscales(
                " abc010101ab1 ",
                "  Aceros del Norte ",
                " 601 ",
                "64000",
                " g03 ",
                new DireccionCapturada(" Av. Juárez ", " 12 ", " ", " Centro ", " 64000 ", " Monterrey ")),
            " Pagos@Aceros.MX ",
            "+52 (81) 1234-56.78").Valor;

        Assert.Equal(
            ("Aceros", "pagos@aceros.mx", "8112345678"), (datos.Nombre, datos.Correo!.Valor, datos.Telefono));
        var fiscales = datos.Fiscales!;
        Assert.Equal(
            ("ABC010101AB1", "Aceros del Norte", "601", "64000", "G03"),
            (fiscales.Rfc.Valor, fiscales.NombreFiscal, fiscales.RegimenFiscal, fiscales.CodigoPostal, fiscales.UsoCfdi));
        Assert.Equal(
            Direccion.Reconstituir("Av. Juárez", "12", null, "Centro", "64000", "Monterrey", "Nuevo León"),
            fiscales.Domicilio);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("  ", " - ")]
    public void Solo_el_nombre_es_obligatorio(string? correo, string? telefono)
    {
        var datos = Datos(correo: correo, telefono: telefono).Valor;

        Assert.Equal("Aceros", datos.Nombre);
        Assert.Null(datos.Fiscales);
        Assert.Null(datos.Correo);
        Assert.Null(datos.Telefono);
    }

    [Fact]
    public void Los_errores_de_forma_salen_juntos_por_campo()
    {
        var error = Assert.IsType<ErrorDeValidacion>(
            Datos(null, Fiscales(null, null, null, null, null, conDomicilio: false), "x", "1").Error);

        Assert.Equal(
            [
                "nombre", "correo", "telefono", "rfc", "nombreFiscal", "regimenFiscal", "usoCfdi", "domicilio.calle",
                "domicilio.numeroExterior", "domicilio.colonia", "domicilio.codigoPostal", "domicilio.municipio",
            ],
            error.Errores.Keys);
    }

    [Fact]
    public void El_nombre_es_obligatorio_y_admite_hasta_300_caracteres()
    {
        const string mensaje = "El nombre es obligatorio y admite hasta 300 caracteres.";

        Assert.True(Datos(new string('A', 300)).EsExito);
        Assert.Equal(mensaje, ErrorUnico(Datos(new string('A', 301)).Error, "nombre"));
        Assert.Equal(mensaje, ErrorUnico(Datos("  ").Error, "nombre"));
    }

    [Fact]
    public void El_nombre_fiscal_es_obligatorio_y_admite_hasta_300_caracteres()
    {
        const string mensaje = "El nombre fiscal es obligatorio y admite hasta 300 caracteres.";

        Assert.True(Fiscales(nombre: new string('A', 300)).EsExito);
        Assert.Equal(mensaje, ErrorUnico(Fiscales(nombre: new string('A', 301)).Error, "nombreFiscal"));
        Assert.Equal(mensaje, ErrorUnico(Fiscales(nombre: "  ").Error, "nombreFiscal"));
        Assert.Equal(
            "El SAT no admite el carácter | en las facturas. Quítalo.",
            ErrorUnico(Fiscales(nombre: "ACEROS | NORTE").Error, "nombreFiscal"));
    }

    [Theory]
    [InlineData("G03", true)]
    [InlineData("X001", true)]
    [InlineData("G0", false)]
    [InlineData("CP011", false)]
    [InlineData("G-3", false)]
    public void El_uso_de_cfdi_tiene_la_forma_de_una_clave(string uso, bool valido)
    {
        var datos = Fiscales(uso: uso);

        Assert.Equal(valido, datos.EsExito);
        if (!valido)
        {
            Assert.Equal(
                "El uso de CFDI es la clave del catálogo del SAT, por ejemplo G03.", ErrorUnico(datos.Error, "usoCfdi"));
        }
    }

    [Theory]
    [InlineData("cn01", "El uso CN01 es solo para recibos de nómina. Elige el que pide el cliente.")]
    [InlineData("CP01", "El uso CP01 es solo para recibos de pago. Elige el que pide el cliente.")]
    public void Los_usos_de_nomina_y_de_pagos_no_son_de_un_cliente(string uso, string mensaje) =>
        Assert.Equal(mensaje, ErrorUnico(Fiscales(uso: uso).Error, "usoCfdi"));

    [Theory]
    [InlineData("812345678")]
    [InlineData("81234567890")]
    [InlineData("81234567ab")]
    [InlineData("528112345678")]
    public void El_telefono_tiene_10_digitos(string telefono) =>
        Assert.Equal("El teléfono debe tener 10 dígitos.", ErrorUnico(Datos(telefono: telefono).Error, "telefono"));

    [Fact]
    public void Un_cliente_extranjero_todavia_no_se_admite() =>
        Assert.Equal(
            "El RFC XEXX010101000 es de clientes extranjeros, que todavía no se pueden facturar aquí.",
            ErrorUnico(Fiscales(Rfc.Extranjero, regimen: "616", uso: "S01").Error, "rfc"));

    [Fact]
    public void El_regimen_y_el_uso_aplican_al_tipo_de_persona_del_rfc()
    {
        var moral = Fiscales().Valor;
        var fisica = Fiscales("ABCD010101AB1", regimen: "612", uso: "D01").Valor;

        Assert.Null(moral.RevisarEnCatalogos(Claves.Regimen601, Claves.UsoG03));
        Assert.Null(fisica.RevisarEnCatalogos(Claves.Regimen612, Claves.UsoD01));
        Assert.Equal(
            "El uso D01 (Honorarios médicos) no aplica a una persona moral, que es lo que indica el RFC.",
            ErrorUnico(Fiscales(uso: "D01").Valor.RevisarEnCatalogos(Claves.Regimen601, Claves.UsoD01), "usoCfdi"));
        Assert.Equal(
            "El uso X01 (Solo morales) no aplica a una persona física, que es lo que indica el RFC.",
            ErrorUnico(
                fisica.RevisarEnCatalogos(
                    Claves.Regimen612,
                    Claves.UsoG03 with
                    {
                        Clave = "X01",
                        Descripcion = "Solo morales",
                        Atributos = new Dictionary<string, string> { ["moral"] = "true" },
                    }),
                "usoCfdi"));
        Assert.Equal(
            "El régimen 612 (Actividades Empresariales) no aplica a una persona moral, que es lo que indica el RFC.",
            ErrorUnico(moral.RevisarEnCatalogos(Claves.Regimen612, Claves.UsoG03), "regimenFiscal"));
    }

    [Fact]
    public void RF_FIS_04_el_uso_se_admite_con_el_regimen_del_cliente() =>
        Assert.Equal(
            "El uso G03 (Gastos en general) no se admite con el régimen fiscal 616. Elige otro uso.",
            ErrorUnico(
                Fiscales("ABCD010101AB1", regimen: "616").Valor.RevisarEnCatalogos(Claves.Regimen616, Claves.UsoG03),
                "usoCfdi"));

    [Fact]
    public void Las_claves_que_no_estan_vigentes_salen_juntas()
    {
        var error = Fiscales().Valor.RevisarEnCatalogos(null, null)!;

        Assert.Equal(["regimenFiscal", "usoCfdi"], error.Errores.Keys);
        Assert.Equal(["El uso de CFDI G03 no está vigente en el catálogo del SAT."], error.Errores["usoCfdi"]);
    }

    [Fact]
    public void El_publico_en_general_lleva_el_regimen_616_y_el_uso_S01()
    {
        Assert.Null(Fiscales(Rfc.PublicoEnGeneral, "PUBLICO EN GENERAL", "616", uso: "S01").Valor
            .RevisarEnCatalogos(Claves.Regimen616, Claves.UsoS01));
        var error = Fiscales(Rfc.PublicoEnGeneral, "PUBLICO EN GENERAL", "612", uso: "G03").Valor
            .RevisarEnCatalogos(Claves.Regimen612, Claves.UsoG03)!;
        Assert.Equal(["regimenFiscal", "usoCfdi"], error.Errores.Keys);
        Assert.Equal(["El público en general lleva el régimen 616."], error.Errores["regimenFiscal"]);
        Assert.Equal(["El público en general lleva el uso de CFDI S01."], error.Errores["usoCfdi"]);
    }

    [Fact]
    public void RF_COM_01_los_datos_fiscales_piden_el_domicilio_completo_y_el_estado_sale_del_codigo_postal()
    {
        var fiscales = Fiscales(cp: "06600").Valor;

        Assert.Equal("06600", fiscales.CodigoPostal);
        Assert.Equal(Crear.Direccion("06600"), fiscales.Domicilio);
        Assert.Equal("Ciudad de México", fiscales.Domicilio!.Estado);
        Assert.Equal(
            "La calle es obligatoria y admite hasta 100 caracteres.",
            ErrorUnico(Fiscales(domicilio: Crear.Domicilio() with { Calle = " " }).Error, "domicilio.calle"));
        Assert.Equal(
            "El código postal 64000 no está vigente en el catálogo del SAT.",
            ErrorUnico(
                DatosFiscales.Crear("ABC010101AB1", "ACEROS", "601", "G03", Crear.Domicilio(), null).Error,
                "domicilio.codigoPostal"));
    }

    [Fact]
    public void RF_COM_01_del_publico_en_general_basta_el_codigo_postal()
    {
        var soloCp = new DireccionCapturada(null, " ", null, "", " 64000 ", null);
        var publico = DatosFiscales.Crear(
            Rfc.PublicoEnGeneral, "PUBLICO EN GENERAL", "616", "S01", soloCp, Claves.CodigoPostal("64000")).Valor;

        Assert.Equal(("64000", null), (publico.CodigoPostal, publico.Domicilio));
        Assert.Equal(
            Crear.Direccion(),
            Fiscales(Rfc.PublicoEnGeneral, "PUBLICO EN GENERAL", "616", uso: "S01").Valor.Domicilio);
        Assert.Equal(
            "El código postal debe tener 5 dígitos.",
            ErrorUnico(
                DatosFiscales.Crear(Rfc.PublicoEnGeneral, "PUBLICO", "616", "S01", soloCp with { CodigoPostal = "6400" }, null)
                    .Error,
                "domicilio.codigoPostal"));
        Assert.Equal(
            "El código postal 64000 no está vigente en el catálogo del SAT.",
            ErrorUnico(
                DatosFiscales.Crear(Rfc.PublicoEnGeneral, "PUBLICO", "616", "S01", soloCp, null).Error,
                "domicilio.codigoPostal"));
        Assert.Equal(
            ["domicilio.calle", "domicilio.numeroExterior", "domicilio.colonia", "domicilio.municipio"],
            Assert.IsType<ErrorDeValidacion>(Fiscales(domicilio: soloCp).Error).Errores.Keys);
    }

    [Fact]
    public void RF_COM_01_el_domicilio_se_guarda_y_se_reconstruye_con_el_cliente()
    {
        var conInterior = Fiscales(domicilio: Crear.Domicilio() with { NumeroInterior = "4B" }).Valor;
        var cliente = Cliente.Crear(Datos(fiscales: conInterior).Valor);

        Assert.Equal(conInterior, cliente.Fiscales);
        Assert.Equal(
            ("Av. Constitución", "100", "4B", "Centro", "Monterrey", "Nuevo León"),
            (cliente.DomicilioCalle, cliente.DomicilioNumeroExterior, cliente.DomicilioNumeroInterior,
                cliente.DomicilioColonia, cliente.DomicilioMunicipio, cliente.DomicilioEstado));
        Assert.True(cliente.Editar(Datos().Valor));
        Assert.Equal(
            (null, null, null, null, null, null),
            (cliente.DomicilioCalle, cliente.DomicilioNumeroExterior, cliente.DomicilioNumeroInterior,
                cliente.DomicilioColonia, cliente.DomicilioMunicipio, cliente.DomicilioEstado));
    }

    [Fact]
    public void Un_cliente_nuevo_esta_activo_y_se_busca_sin_acentos_por_cualquiera_de_sus_nombres()
    {
        var fiscales = Fiscales(nombre: "Señales y Construcción").Valor;
        var cliente = Cliente.Crear(Datos("Señalética Núñez", fiscales, "a@b.mx", "8112345678").Valor);

        Assert.True(cliente.Activo);
        Assert.Equal("senaletica nunez abc010101ab1 senales y construccion", cliente.Busqueda);
        Assert.Equal(fiscales, cliente.Fiscales);
        Assert.Equal(
            ("Señalética Núñez", "a@b.mx", "8112345678"), (cliente.Nombre, cliente.Correo!.Valor, cliente.Telefono));
    }

    [Fact]
    public void Un_cliente_puede_no_tener_datos_fiscales()
    {
        var cliente = Crear.SinDatosFiscales("Prospecto");

        Assert.Null(cliente.Fiscales);
        Assert.Null(cliente.Rfc);
        Assert.Equal("prospecto", cliente.Busqueda);
        Assert.False(cliente.Editar(Datos("Prospecto").Valor));
    }

    [Fact]
    public void Editar_regresa_si_algo_cambio()
    {
        var cliente = Crear.Cliente();
        var otros = Fiscales("XYZ010101AB1", "Aceros del Sur");

        Assert.False(cliente.Editar(Datos(fiscales: Fiscales()).Valor));
        Assert.True(cliente.Editar(Datos(fiscales: otros).Valor));
        Assert.Equal("aceros xyz010101ab1 aceros del sur", cliente.Busqueda);
        Assert.True(cliente.Editar(Datos(fiscales: otros, telefono: "8112345678").Valor));
        Assert.Equal("8112345678", cliente.Telefono);
    }

    [Fact]
    public void Los_datos_fiscales_se_pueden_agregar_y_quitar_despues()
    {
        var cliente = Crear.SinDatosFiscales();

        Assert.True(cliente.Editar(Datos(fiscales: Fiscales()).Valor));
        Assert.Equal(Fiscales().Valor, cliente.Fiscales);
        Assert.True(cliente.Editar(Datos().Valor));
        Assert.Null(cliente.Fiscales);
        Assert.Null(cliente.NombreFiscal);
        Assert.Equal("aceros", cliente.Busqueda);
    }

    [Fact]
    public void Desactivar_es_una_baja_logica()
    {
        var cliente = Crear.Cliente();

        cliente.Desactivar();

        Assert.False(cliente.Activo);
        Assert.Equal("ABC010101AB1", cliente.Rfc!.Valor);
    }
}
