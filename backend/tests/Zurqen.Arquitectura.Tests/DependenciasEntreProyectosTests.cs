using Zurqen.Arquitectura.Tests.Soporte;

namespace Zurqen.Arquitectura.Tests;

/// <summary>
/// RNF-MAN-01: reglas de dependencia del monolito modular (CLAUDE.md). Los proyectos se descubren por carpeta,
/// así que Fiscal, Comercial y los demás quedan cubiertos al crearse.
/// </summary>
public sealed class DependenciasEntreProyectosTests
{
    [Fact]
    public void Cada_proyecto_de_src_esta_cubierto()
    {
        Assert.Contains(Solucion.Componentes, c => c.Tipo == TipoDeComponente.Compartido);
        Assert.Contains(Solucion.Componentes, c => c.Nombre == "Zurqen.Api");
        Assert.Contains(Solucion.Componentes, c => c.Nombre == "Zurqen.Worker");
        Assert.Contains(Solucion.Componentes, c => c.Nombre == "Zurqen.Nucleo");

        // Si un ensamblado no carga, ningún host lo compone: agrégalo a Zurqen.Api y Zurqen.Worker.
        Assert.All(Solucion.Componentes, c => Assert.NotNull(Solucion.Ensamblado(c)));
    }

    [Fact]
    public void Los_proyectos_respetan_las_reglas_de_dependencia()
    {
        var violaciones = ReglasDeDependencia.Violaciones(Solucion.Componentes, Solucion.Referencias);

        Assert.True(violaciones.Count == 0, string.Join(Environment.NewLine, violaciones));
    }

    [Fact]
    public void Cada_contrato_tiene_la_implementacion_de_su_modulo()
    {
        var implementaciones = Solucion.DeTipo(TipoDeComponente.Implementacion).Select(c => c.Modulo).ToHashSet();

        Assert.All(Solucion.DeTipo(TipoDeComponente.Contratos), c => Assert.Contains(c.Modulo, implementaciones));
    }
}

/// <summary>
/// Las reglas aplicadas a referencias inventadas: demuestran que la prueba de arriba fallaría si, por ejemplo,
/// un módulo referenciara la implementación de otro.
/// </summary>
public sealed class ReglasDeDependenciaTests
{
    private static readonly Componente Compartido = new(Componente.Compartido, TipoDeComponente.Compartido);
    private static readonly Componente Api = new("Zurqen.Api", TipoDeComponente.Host);
    private static readonly Componente Nucleo = new("Zurqen.Nucleo", TipoDeComponente.Implementacion, "Nucleo");
    private static readonly Componente NucleoContratos = new("Zurqen.Nucleo.Contratos", TipoDeComponente.Contratos, "Nucleo");
    private static readonly Componente Fiscal = new("Zurqen.Fiscal", TipoDeComponente.Implementacion, "Fiscal");
    private static readonly Componente Comercial = new("Zurqen.Comercial", TipoDeComponente.Implementacion, "Comercial");
    private static readonly Componente ComercialContratos = new("Zurqen.Comercial.Contratos", TipoDeComponente.Contratos, "Comercial");
    private static readonly Componente Facturacion = new("Zurqen.Facturacion", TipoDeComponente.Implementacion, "Facturacion");

    private static readonly Componente[] Todos =
        [Compartido, Api, Nucleo, NucleoContratos, Fiscal, Comercial, ComercialContratos, Facturacion];

    private static IReadOnlyList<string> Revisar(Componente origen, params Componente[] destinos) =>
        ReglasDeDependencia.Violaciones(Todos, c => c == origen ? destinos.Select(d => d.Nombre) : []);

    [Fact]
    public void Un_modulo_que_referencia_la_implementacion_de_otro_es_violacion()
    {
        var violacion = Assert.Single(Revisar(Facturacion, Comercial));

        Assert.Contains("Zurqen.Facturacion no puede referenciar Zurqen.Comercial", violacion);
        Assert.Contains("regla 1", violacion);
    }

    [Fact]
    public void Un_modulo_puede_referenciar_Compartido_sus_contratos_y_los_contratos_de_otros()
    {
        Assert.Empty(Revisar(Facturacion, Compartido, ComercialContratos, NucleoContratos));
        Assert.Empty(Revisar(Comercial, Compartido, ComercialContratos));
    }

    [Fact]
    public void Nucleo_y_Fiscal_no_dependen_de_ningun_otro_modulo()
    {
        Assert.Contains("regla 4", Assert.Single(Revisar(Nucleo, ComercialContratos)));
        Assert.Contains("regla 4", Assert.Single(Revisar(Fiscal, NucleoContratos)));
        Assert.Contains("regla 4", Assert.Single(Revisar(Fiscal, Nucleo)));
    }

    [Fact]
    public void Compartido_no_depende_de_ningun_modulo()
    {
        Assert.Single(Revisar(Compartido, NucleoContratos));
    }

    [Fact]
    public void Los_contratos_no_dependen_de_su_implementacion()
    {
        Assert.Single(Revisar(ComercialContratos, Comercial));
    }

    [Fact]
    public void Nadie_depende_de_un_host_y_los_hosts_componen_todo()
    {
        Assert.Single(Revisar(Comercial, Api));
        Assert.Empty(Revisar(Api, Compartido, Nucleo, Comercial, Facturacion));
    }

    [Theory]
    [InlineData("Modulos/Nucleo/Zurqen.Nucleo/Zurqen.Nucleo.csproj", "Zurqen.Nucleo", TipoDeComponente.Implementacion)]
    [InlineData("Modulos/Comercial/Zurqen.Comercial.Contratos/Zurqen.Comercial.Contratos.csproj", "Zurqen.Comercial.Contratos", TipoDeComponente.Contratos)]
    [InlineData("Compartido/Zurqen.Compartido/Zurqen.Compartido.csproj", "Zurqen.Compartido", TipoDeComponente.Compartido)]
    [InlineData("Zurqen.Worker/Zurqen.Worker.csproj", "Zurqen.Worker", TipoDeComponente.Host)]
    public void Clasifica_los_proyectos_por_su_carpeta(string ruta, string nombre, TipoDeComponente tipo)
    {
        var componente = Solucion.Clasificar(ruta);

        Assert.Equal(nombre, componente.Nombre);
        Assert.Equal(tipo, componente.Tipo);
    }

    [Theory]
    [InlineData("Zurqen.Utilerias/Zurqen.Utilerias.csproj")]
    [InlineData("Modulos/Comercial/Zurqen.Ventas/Zurqen.Ventas.csproj")]
    [InlineData("Modulos/Comercial/Zurqen.Comercial/Zurqen.Comercial.Contratos.csproj")]
    public void Un_proyecto_fuera_de_la_convencion_es_error(string ruta)
    {
        Assert.Throws<InvalidOperationException>(() => Solucion.Clasificar(ruta));
    }
}
