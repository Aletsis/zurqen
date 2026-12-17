using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Tests.Composicion;

/// <summary>RF-NUC-13, RNF-MAN-03: los hosts componen los módulos con sus manifiestos.</summary>
public sealed class ComposicionDeModulosTests
{
    private sealed class ModuloDePrueba(ManifiestoDeModulo manifiesto) : IModulo
    {
        public List<string> Registrados { get; } = [];

        public ManifiestoDeModulo Manifiesto => manifiesto;

        public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion) =>
            Registrados.Add(manifiesto.Clave);

        public void MapearEndpoints(IEndpointRouteBuilder rutas) => rutas.MapGet("/cosas", () => "ok");
    }

    private static ManifiestoDeModulo M(string clave, bool esBase = false, params string[] dependencias) =>
        new(clave, clave, "Descripción", esBase, dependencias, [Declaracion(clave + "Ver")]);

    private static DeclaracionDePermiso Declaracion(string nombre) => new(new Permiso(nombre), "Grupo", nombre, "Texto.");

    [Fact]
    public void Registra_los_servicios_de_cada_modulo_y_sus_manifiestos_en_orden()
    {
        var nucleo = new ModuloDePrueba(M("nucleo", esBase: true));
        var comercial = new ModuloDePrueba(M("comercial"));
        var facturacion = new ModuloDePrueba(M("facturacion", false, "comercial"));
        var servicios = new ServiceCollection();

        servicios.AgregarModulos(new ConfigurationBuilder().Build(), [nucleo, comercial, facturacion]);

        Assert.Equal(["nucleo"], nucleo.Registrados);
        Assert.Equal(["comercial"], comercial.Registrados);
        Assert.Equal(["facturacion"], facturacion.Registrados);
        var compuestos = servicios.BuildServiceProvider().GetRequiredService<ModulosCompuestos>();
        Assert.Equal(["nucleo", "comercial", "facturacion"], compuestos.Manifiestos.Select(m => m.Clave));
    }

    [Fact]
    public void No_arranca_con_manifiestos_invalidos_ni_registra_nada()
    {
        var comercial = new ModuloDePrueba(M("comercial"));

        var error = Assert.Throws<InvalidOperationException>(() => new ServiceCollection()
            .AgregarModulos(new ConfigurationBuilder().Build(), [comercial, new ModuloDePrueba(M("comercial"))]));

        Assert.Equal("Dos módulos usan la clave comercial.", error.Message);
        Assert.Empty(comercial.Registrados);
    }

    [Fact]
    public void Manifiestos_validos_no_tienen_problema() =>
        Assert.Null(ComposicionDeModulos.ProblemaConLosManifiestos(
            [M("nucleo", esBase: true), M("comercial"), M("facturacion", false, "comercial")]));

    [Fact]
    public void Una_dependencia_que_el_host_no_compone_es_un_problema() =>
        Assert.Equal(
            "El módulo facturacion depende de comercial, que el host no compone.",
            ComposicionDeModulos.ProblemaConLosManifiestos([M("facturacion", false, "comercial")]));

    [Theory]
    [InlineData("nucleo")]
    [InlineData("facturacion")]
    public void No_se_depende_de_un_modulo_base_ni_de_si_mismo(string dependencia) =>
        Assert.Equal(
            $"El módulo facturacion no puede depender de {dependencia}: los módulos base siempre están activos y un "
            + "módulo no depende de sí mismo.",
            ComposicionDeModulos.ProblemaConLosManifiestos(
                [M("nucleo", esBase: true), M("facturacion", false, dependencia)]));

    [Fact]
    public void Un_permiso_declarado_en_dos_modulos_es_un_problema()
    {
        var comercial = M("comercial") with { Permisos = [Declaracion("Timbrar")] };
        var facturacion = M("facturacion") with { Permisos = [Declaracion("Timbrar")] };

        Assert.Equal(
            "El permiso Timbrar está declarado más de una vez; los nombres de permiso son únicos en la plataforma.",
            ComposicionDeModulos.ProblemaConLosManifiestos([comercial, facturacion]));
    }

    [Fact]
    public async Task Publica_cada_modulo_bajo_su_clave_y_exige_activo_el_que_no_es_base()
    {
        await using var app = WebApplication.CreateSlimBuilder().Build();

        app.MapGroup("/api/v1").MapearModulos(
            [new ModuloDePrueba(M("nucleo", esBase: true)), new ModuloDePrueba(M("comercial"))]);

        var endpoints = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(d => d.Endpoints)
            .OfType<RouteEndpoint>()
            .ToDictionary(
                e => e.RoutePattern.RawText!,
                e => e.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).ToList());
        Assert.Equal(["/api/v1/nucleo/cosas", "/api/v1/comercial/cosas"], endpoints.Keys);
        Assert.Empty(endpoints["/api/v1/nucleo/cosas"]);
        Assert.Equal(["ModuloActivo:comercial"], endpoints["/api/v1/comercial/cosas"]);
    }
}
