using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Funciones;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>RF-NUC-03 (S1 D4): cada empresa define sus funciones y nace con Ventas, Administración y Dirección.</summary>
public sealed class FuncionTests
{
    [Fact]
    public void Cada_empresa_nace_con_las_tres_de_sistema()
    {
        var funciones = Funcion.DeSistema();

        Assert.Equal(["Ventas", "Administración", "Dirección"], funciones.Select(f => f.Nombre));
        Assert.Equal([Plantilla.Ventas, Plantilla.Administracion, Plantilla.Direccion], funciones.Select(f => f.Plantilla));
        Assert.Equal([false, false, true], funciones.Select(f => f.SegundoFactorObligatorio));
        Assert.Equal([false, false, true], funciones.Select(f => f.EsDireccion));
        Assert.Equal(3, funciones.Select(f => f.Id).Distinct().Count());
        Assert.NotSame(funciones[0], Funcion.DeSistema()[0]);
    }

    [Fact]
    public void Una_funcion_propia_toma_el_nombre_sin_espacios_y_puede_no_tener_plantilla()
    {
        var funcion = Funcion.Crear("  Almacén  ", null).Valor;

        Assert.Equal("Almacén", funcion.Nombre);
        Assert.Null(funcion.Plantilla);
        Assert.False(funcion.SegundoFactorObligatorio);
        Assert.False(funcion.EsDireccion);
    }

    [Fact]
    public void La_plantilla_Direccion_exige_segundo_factor_desde_el_inicio()
    {
        var funcion = Funcion.Crear("Dirección", Plantilla.Direccion).Valor;

        Assert.True(funcion.SegundoFactorObligatorio);
        Assert.True(funcion.EsDireccion);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void El_nombre_es_obligatorio(string? nombre)
    {
        var error = Assert.IsType<ErrorDeValidacion>(Funcion.Crear(nombre, Plantilla.Ventas).Error);

        Assert.Equal(["Escribe el nombre de la función."], error.Errores["nombre"]);
    }

    [Fact]
    public void El_nombre_admite_hasta_60_caracteres()
    {
        Assert.True(Funcion.Crear(new string('a', 60), null).EsExito);
        var error = Assert.IsType<ErrorDeValidacion>(Funcion.Crear(new string('a', 61), null).Error);

        Assert.Equal(["El nombre de la función admite hasta 60 caracteres."], error.Errores["nombre"]);
    }

    [Fact]
    public void Una_plantilla_que_no_existe_se_rechaza()
    {
        var error = Assert.IsType<ErrorDeValidacion>(Funcion.Crear("Otra", (Plantilla)99).Error);

        Assert.Equal(["La plantilla de la función no existe."], error.Errores["plantilla"]);
    }

    [Fact]
    public void La_empresa_decide_el_segundo_factor_de_las_demas_funciones()
    {
        var ventas = Funcion.Crear("Ventas", Plantilla.Ventas).Valor;

        Assert.True(ventas.ExigirSegundoFactor(true).EsExito);
        Assert.True(ventas.SegundoFactorObligatorio);
        Assert.True(ventas.ExigirSegundoFactor(false).EsExito);
        Assert.False(ventas.SegundoFactorObligatorio);
    }

    [Fact]
    public void Direccion_nunca_deja_de_exigir_segundo_factor()
    {
        var direccion = Funcion.Crear("Dirección", Plantilla.Direccion).Valor;

        var error = Assert.IsType<ErrorDeRegla>(direccion.ExigirSegundoFactor(false).Error);

        Assert.Equal("El segundo factor siempre es obligatorio para Dirección.", error.Mensaje);
        Assert.True(direccion.SegundoFactorObligatorio);
        Assert.True(direccion.ExigirSegundoFactor(true).EsExito);
    }

    [Fact]
    public void Se_muestran_primero_las_de_plantilla_y_luego_las_demas_por_nombre()
    {
        var zeta = Funcion.Crear("Zeta", null).Valor;
        var almacen = Funcion.Crear("Almacén", null).Valor;
        var deSistema = Funcion.DeSistema();

        var orden = Funcion.EnOrden([zeta, deSistema[2], almacen, deSistema[0], deSistema[1]]);

        Assert.Equal(["Ventas", "Administración", "Dirección", "Almacén", "Zeta"], orden.Select(f => f.Nombre));
    }
}
