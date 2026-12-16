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
        Assert.Equal("VerAlgo", new RequisitoDePermiso("VerAlgo").Permiso);
        Assert.Equal("Permiso:", AutorizacionPorPermiso.PrefijoDePolitica);
    }
}
