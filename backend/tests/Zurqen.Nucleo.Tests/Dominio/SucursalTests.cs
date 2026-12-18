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
        Assert.IsType<ErrorDeValidacion>(DatosDeSucursal.Crear(clave, nombre, cp).Error);

    [Fact]
    public void Los_datos_se_limpian_y_la_clave_queda_en_mayusculas()
    {
        var datos = DatosDeSucursal.Crear(" norte-01 ", " Sucursal Norte ", " 64000 ").Valor;

        Assert.Equal(("NORTE-01", "Sucursal Norte", "64000"), (datos.Clave, datos.Nombre, datos.CodigoPostal));
    }

    [Fact]
    public void Sin_datos_regresa_todos_los_errores_juntos()
    {
        var error = Invalidos(null, null, null);

        Assert.Equal([MensajeDeClave], error.Errores["clave"]);
        Assert.Equal(["El nombre es obligatorio y admite hasta 100 caracteres."], error.Errores["nombre"]);
        Assert.Equal(["El código postal debe tener 5 dígitos."], error.Errores["codigoPostal"]);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("ABCDEFGHIJK")]
    [InlineData("NORTE 1")]
    [InlineData("PEÑA")]
    [InlineData("A_1")]
    public void Una_clave_invalida_se_rechaza(string clave) =>
        Assert.Equal(["clave"], Invalidos(clave, "Norte", "64000").Errores.Keys);

    [Theory]
    [InlineData("")]
    [InlineData("6400")]
    [InlineData("640000")]
    [InlineData("6400A")]
    public void Un_codigo_postal_mal_formado_se_rechaza(string cp) =>
        Assert.Equal(["codigoPostal"], Invalidos("NORTE", "Norte", cp).Errores.Keys);

    [Fact]
    public void La_clave_y_el_nombre_admiten_hasta_su_maximo()
    {
        Assert.True(DatosDeSucursal.Crear("ABCDEFGHIJ", new string('x', 100), "64000").EsExito);
        Assert.Equal(["nombre"], Invalidos("A", new string('x', 101), "64000").Errores.Keys);
    }

    [Fact]
    public void La_Matriz_toma_el_codigo_postal_del_domicilio_fiscal_y_nace_activa()
    {
        var matriz = Sucursal.Matriz(Crear.Empresa());

        Assert.Equal(("MATRIZ", "Matriz", "64000", true), (matriz.Clave, matriz.Nombre, matriz.CodigoPostal, matriz.Activa));
    }

    [Fact]
    public void Un_codigo_postal_que_no_esta_vigente_no_crea_ni_cambia_la_sucursal()
    {
        var datos = DatosDeSucursal.Crear("SUR", "Sur", "99999").Valor;
        var sucursal = Crear.Sucursal();

        foreach (var error in new[] { Sucursal.Crear(datos, null).Error, sucursal.Editar(datos, null).Error })
        {
            Assert.Equal(
                ["El código postal 99999 no está vigente en el catálogo del SAT."],
                Assert.IsType<ErrorDeValidacion>(error).Errores["codigoPostal"]);
        }

        Assert.Equal(("NORTE", "Sucursal Norte", "64000"), (sucursal.Clave, sucursal.Nombre, sucursal.CodigoPostal));
    }

    [Theory]
    [InlineData("SUR", "Sucursal Norte", "64000")]
    [InlineData("NORTE", "Sur", "64000")]
    [InlineData("NORTE", "Sucursal Norte", "06600")]
    public void Editar_cambia_cada_dato(string clave, string nombre, string cp)
    {
        var sucursal = Crear.Sucursal();

        Assert.True(sucursal.Editar(DatosDeSucursal.Crear(clave, nombre, cp).Valor, Claves.CodigoPostal(cp)).Valor);

        Assert.Equal((clave, nombre, cp), (sucursal.Clave, sucursal.Nombre, sucursal.CodigoPostal));
    }

    [Fact]
    public void Editar_con_lo_mismo_no_es_un_cambio() =>
        Assert.False(Crear.Sucursal()
            .Editar(DatosDeSucursal.Crear("norte", "Sucursal Norte", "64000").Valor, Claves.CodigoPostal("64000")).Valor);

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
