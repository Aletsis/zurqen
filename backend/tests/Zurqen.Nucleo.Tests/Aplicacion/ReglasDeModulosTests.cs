using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Modulos;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>RF-NUC-13: dependencias en ambos sentidos y módulos base siempre activos.</summary>
public sealed class ReglasDeModulosTests
{
    private static readonly ManifiestoDeModulo Nucleo = M("nucleo", "Núcleo", esBase: true);
    private static readonly ManifiestoDeModulo Fiscal = M("fiscal", "Fiscal", esBase: true);
    private static readonly ManifiestoDeModulo Comercial = M("comercial", "Comercial");
    private static readonly ManifiestoDeModulo Almacenes = M("almacenes", "Almacenes");
    private static readonly ManifiestoDeModulo Facturacion = M("facturacion", "Facturación", false, "comercial");
    private static readonly ManifiestoDeModulo PuntoDeVenta =
        M("punto-de-venta", "Punto de venta", false, "comercial", "almacenes");

    private readonly ReglasDeModulos reglas = new([Nucleo, Fiscal, Comercial, Almacenes, Facturacion, PuntoDeVenta]);

    private static ManifiestoDeModulo M(string clave, string nombre, bool esBase = false, params string[] dependencias) =>
        new(clave, nombre, "Descripción.", esBase, dependencias, []);

    [Fact]
    public void Los_activos_son_los_base_y_los_activados_que_existen_en_el_orden_del_host()
    {
        Assert.Equal(
            ["nucleo", "fiscal", "comercial", "facturacion"],
            reglas.Activos(["facturacion", "retirado", "comercial", "nucleo"]));
        Assert.Equal(["nucleo", "fiscal"], reglas.Activos([]));
    }

    [Fact]
    public void Busca_un_modulo_por_su_clave()
    {
        Assert.Same(Facturacion, reglas.Buscar("facturacion"));
        Assert.Null(reglas.Buscar("Facturacion"));
        Assert.Equal([Nucleo, Fiscal, Comercial, Almacenes, Facturacion, PuntoDeVenta], reglas.Manifiestos);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData(" , ", "")]
    [InlineData("nucleo,fiscal", "")]
    [InlineData("Facturacion, comercial,comercial", "comercial,facturacion")]
    public void Una_empresa_nueva_nace_con_los_modulos_pedidos_sin_los_base(string? claves, string esperados) =>
        Assert.Equal(esperados, string.Join(",", reglas.ParaEmpresaNueva(claves).Valor.Select(m => m.Clave)));

    [Fact]
    public void Para_una_empresa_nueva_informa_juntos_los_que_no_existen_y_los_que_les_falta_su_dependencia()
    {
        var error = Assert.IsType<ErrorDeValidacion>(reglas.ParaEmpresaNueva("tienda,facturacion,almacenes").Error);

        Assert.Equal(["modulos"], error.Errores.Keys);
        Assert.Equal(
            ["No existe el módulo tienda.", "Para activar Facturación primero activa: Comercial."],
            error.Errores["modulos"]);
    }

    [Fact]
    public void Se_activa_un_modulo_con_sus_dependencias_activas()
    {
        Assert.Null(reglas.ValidarCambio(Comercial, true, ["nucleo", "fiscal"]));
        Assert.Null(reglas.ValidarCambio(Facturacion, true, ["nucleo", "fiscal", "comercial"]));
    }

    [Fact]
    public void Activar_sin_dependencias_es_un_error_que_las_nombra_en_orden()
    {
        Assert.Equal(
            new ErrorDeRegla("Para activar Punto de venta primero activa: Comercial, Almacenes."),
            reglas.ValidarCambio(PuntoDeVenta, true, ["nucleo", "fiscal"]));
        Assert.Equal(
            new ErrorDeRegla("Para activar Punto de venta primero activa: Almacenes."),
            reglas.ValidarCambio(PuntoDeVenta, true, ["nucleo", "fiscal", "comercial"]));
    }

    [Fact]
    public void Desactivar_con_dependientes_activos_es_un_error_que_los_nombra()
    {
        Assert.Equal(
            new ErrorDeRegla("Para desactivar Comercial primero desactiva: Facturación, Punto de venta."),
            reglas.ValidarCambio(Comercial, false, ["nucleo", "fiscal", "comercial", "almacenes", "facturacion", "punto-de-venta"]));
    }

    [Fact]
    public void Se_desactiva_si_nadie_activo_depende_de_el()
    {
        Assert.Null(reglas.ValidarCambio(Comercial, false, ["nucleo", "fiscal", "comercial"]));
        Assert.Null(reglas.ValidarCambio(Facturacion, false, ["nucleo", "fiscal", "comercial", "facturacion"]));
    }

    [Fact]
    public void Un_modulo_base_no_se_desactiva_y_activarlo_no_es_error()
    {
        Assert.Equal(
            new ErrorDeRegla("Fiscal es un módulo base: siempre está activo."),
            reglas.ValidarCambio(Fiscal, false, ["nucleo", "fiscal"]));
        Assert.Null(reglas.ValidarCambio(Nucleo, true, ["nucleo", "fiscal"]));
    }
}
