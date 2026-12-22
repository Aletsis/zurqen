using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Sucursales;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>RF-NUC-14: reglas de una sucursal.</summary>
public sealed class SucursalTests
{
    private const string MensajeDeClave =
        "La clave es obligatoria y admite hasta 10 letras sin acento, números o guiones.";

    private static ErrorDeValidacion Invalidos(string? clave, string? nombre, string? cp) =>
        Assert.IsType<ErrorDeValidacion>(DatosDeSucursal.Crear(clave, nombre, Crear.Capturada(cp), null).Error);

    [Fact]
    public void Los_datos_se_limpian_y_la_clave_queda_en_mayusculas()
    {
        var datos = DatosDeSucursal.Crear(
            " norte-01 ", " Sucursal Norte ", Crear.Capturada(" 64000 "), Claves.CodigoPostal("64000")).Valor;

        Assert.Equal(("NORTE-01", "Sucursal Norte", Crear.Direccion()), (datos.Clave, datos.Nombre, datos.Direccion));
    }

    [Fact]
    public void Sin_datos_regresa_todos_los_errores_juntos()
    {
        var error = Assert.IsType<ErrorDeValidacion>(DatosDeSucursal.Crear(null, null, null, null).Error);

        Assert.Equal([MensajeDeClave], error.Errores["clave"]);
        Assert.Equal(["El nombre es obligatorio y admite hasta 100 caracteres."], error.Errores["nombre"]);
        Assert.Equal(["El código postal debe tener 5 dígitos."], error.Errores["direccion.codigoPostal"]);
        Assert.Equal(["La calle es obligatoria y admite hasta 100 caracteres."], error.Errores["direccion.calle"]);
        Assert.Equal(
            ["clave", "nombre", "direccion.calle", "direccion.numeroExterior", "direccion.colonia", "direccion.codigoPostal",
                "direccion.municipio"],
            error.Errores.Keys);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("ABCDEFGHIJK")]
    [InlineData("NORTE 1")]
    [InlineData("PEÑA")]
    [InlineData("A_1")]
    public void Una_clave_invalida_se_rechaza(string clave) =>
        Assert.Equal(
            ["clave"],
            Assert.IsType<ErrorDeValidacion>(DatosDeSucursal.Crear(
                clave, "Norte", Crear.Capturada(), Claves.CodigoPostal("64000")).Error).Errores.Keys);

    [Theory]
    [InlineData("")]
    [InlineData("6400")]
    [InlineData("640000")]
    [InlineData("6400A")]
    public void Un_codigo_postal_mal_formado_se_rechaza(string cp) =>
        Assert.Equal(["direccion.codigoPostal"], Invalidos("NORTE", "Norte", cp).Errores.Keys);

    [Fact]
    public void La_clave_y_el_nombre_admiten_hasta_su_maximo()
    {
        Resultado<DatosDeSucursal> Con(string clave, int largo) => DatosDeSucursal.Crear(
            clave, new string('x', largo), Crear.Capturada(), Claves.CodigoPostal("64000"));

        Assert.True(Con("ABCDEFGHIJ", 100).EsExito);
        Assert.Equal(["nombre"], Assert.IsType<ErrorDeValidacion>(Con("A", 101).Error).Errores.Keys);
    }

    [Fact]
    public void La_Matriz_toma_el_codigo_postal_del_domicilio_fiscal_y_nace_activa()
    {
        var matriz = Sucursal.Matriz(Crear.Empresa());

        Assert.Equal(("MATRIZ", "Matriz", "64000", true), (matriz.Clave, matriz.Nombre, matriz.CodigoPostal, matriz.Activa));
        Assert.Null(matriz.Direccion);
    }

    [Fact]
    public void Un_codigo_postal_que_no_esta_vigente_se_rechaza() =>
        Assert.Equal(
            ["El código postal 99999 no está vigente en el catálogo del SAT."],
            Invalidos("SUR", "Sur", "99999").Errores["direccion.codigoPostal"]);

    [Fact]
    public void Una_sucursal_nueva_guarda_su_direccion_y_expide_desde_su_codigo_postal()
    {
        var sucursal = Crear.Sucursal(cp: "06600");

        Assert.Equal(Crear.Direccion("06600"), sucursal.Direccion);
        Assert.Equal("06600", sucursal.CodigoPostal);
    }

    [Theory]
    [InlineData("SUR", "Sucursal Norte", "64000")]
    [InlineData("NORTE", "Sur", "64000")]
    [InlineData("NORTE", "Sucursal Norte", "06600")]
    public void Editar_cambia_cada_dato(string clave, string nombre, string cp)
    {
        var sucursal = Crear.Sucursal();

        Assert.True(sucursal.Editar(Crear.DatosDeSucursal(clave, nombre, cp)));

        Assert.Equal(
            (clave, nombre, cp, Crear.Direccion(cp)),
            (sucursal.Clave, sucursal.Nombre, sucursal.CodigoPostal, sucursal.Direccion));
    }

    [Fact]
    public void Editar_solo_la_calle_o_completar_la_direccion_de_la_Matriz_tambien_es_un_cambio()
    {
        var sucursal = Crear.Sucursal();
        var matriz = Sucursal.Matriz(Crear.Empresa());
        var otraCalle = DatosDeSucursal.Crear(
            "NORTE", "Sucursal Norte", Crear.Capturada() with { Calle = "Hidalgo" }, Claves.CodigoPostal("64000")).Valor;

        Assert.True(sucursal.Editar(otraCalle));
        Assert.True(matriz.Editar(Crear.DatosDeSucursal("MATRIZ", "Matriz")));

        Assert.Equal("Hidalgo", sucursal.Direccion!.Calle);
        Assert.Equal(Crear.Direccion(), matriz.Direccion);
    }

    [Fact]
    public void Editar_con_lo_mismo_no_es_un_cambio() =>
        Assert.False(Crear.Sucursal().Editar(Crear.DatosDeSucursal("norte")));

    [Fact]
    public void No_se_desactiva_la_unica_activa()
    {
        var sucursal = Crear.Sucursal();

        var error = sucursal.Desactivar(hayOtraActiva: false).Error;

        Assert.Equal(new ErrorDeRegla(
            "Sucursal Norte es la única sucursal activa; activa o agrega otra antes de desactivarla."), error);
        Assert.True(sucursal.Activa);
    }

    [Fact]
    public void Se_desactiva_si_hay_otra_y_se_vuelve_a_activar()
    {
        var sucursal = Crear.Sucursal();

        Assert.True(sucursal.Desactivar(hayOtraActiva: true).EsExito);
        Assert.False(sucursal.Activa);
        sucursal.Activar();
        Assert.True(sucursal.Activa);
    }
}
