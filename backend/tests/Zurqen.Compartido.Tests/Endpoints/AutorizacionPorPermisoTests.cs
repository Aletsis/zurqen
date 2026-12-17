using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Endpoints;

namespace Zurqen.Compartido.Tests.Endpoints;

/// <summary>RF-NUC-03: un endpoint declara su permiso como política por nombre.</summary>
public sealed class AutorizacionPorPermisoTests
{
    private enum PermisoDePrueba
    {
        VerAlgo,
        CambiarAlgo,
    }

    private sealed class Convenciones : IEndpointConventionBuilder
    {
        public List<Action<EndpointBuilder>> Lista { get; } = [];

        public void Add(Action<EndpointBuilder> convention) => Lista.Add(convention);
    }

    [Fact]
    public void Requerir_permiso_agrega_la_politica_con_el_prefijo_y_el_nombre()
    {
        var convenciones = new Convenciones();

        var regresado = convenciones.RequerirPermiso(PermisoDePrueba.VerAlgo);
        var endpoint = new RouteEndpointBuilder(_ => Task.CompletedTask, RoutePatternFactory.Parse("/algo"), 0);
        convenciones.Lista.ForEach(c => c(endpoint));

        Assert.Same(convenciones, regresado);
        var autorizacion = Assert.Single(endpoint.Metadata.OfType<IAuthorizeData>());
        Assert.Equal("Permiso:VerAlgo", autorizacion.Policy);
        Assert.Empty(endpoint.Metadata.OfType<AuthorizationPolicy>());
    }

    [Fact]
    public void El_requisito_guarda_el_nombre_del_permiso()
    {
        Assert.Equal(["VerAlgo"], new RequisitoDePermiso("VerAlgo").Permisos);
        Assert.Equal("Permiso:", AutorizacionPorPermiso.PrefijoDePolitica);
    }

    [Fact]
    public void Dos_requisitos_son_iguales_si_piden_los_mismos_permisos_en_el_mismo_orden()
    {
        var requisito = new RequisitoDePermiso(["A", "B"]);

        Assert.Equal(requisito, new RequisitoDePermiso(new List<string> { "A", "B" }));
        Assert.Equal(requisito.GetHashCode(), new RequisitoDePermiso(new List<string> { "A", "B" }).GetHashCode());
        Assert.NotEqual(requisito, new RequisitoDePermiso(["B", "A"]));
        Assert.NotEqual(requisito, new RequisitoDePermiso("A"));
        Assert.False(requisito.Equals(null));
    }

    [Fact]
    public void Requerir_alguno_de_varios_permisos_los_junta_en_una_politica()
    {
        var convenciones = new Convenciones();

        convenciones.RequerirAlgunPermiso(PermisoDePrueba.VerAlgo, PermisoDePrueba.CambiarAlgo);

        var endpoint = new RouteEndpointBuilder(_ => Task.CompletedTask, RoutePatternFactory.Parse("/algo"), 0);
        convenciones.Lista.ForEach(c => c(endpoint));
        var autorizacion = Assert.Single(endpoint.Metadata.OfType<IAuthorizeData>());
        Assert.Equal("Permiso:VerAlgo|CambiarAlgo", autorizacion.Policy);
        Assert.Equal(["VerAlgo", "CambiarAlgo"], AutorizacionPorPermiso.PermisosDe(autorizacion.Policy!));
    }

    [Fact]
    public void Requerir_alguno_de_un_solo_permiso_es_un_error_de_programacion()
    {
        var error = Assert.Throws<ArgumentException>(
            () => new Convenciones().RequerirAlgunPermiso(PermisoDePrueba.VerAlgo));
        Assert.StartsWith("Con un solo permiso, usa RequerirPermiso.", error.Message);
    }

    [Theory]
    [InlineData("Sesion")]
    [InlineData("permiso:VerAlgo")]
    public void Una_politica_que_no_es_de_permisos_no_tiene_permisos(string politica) =>
        Assert.Null(AutorizacionPorPermiso.PermisosDe(politica));
}
