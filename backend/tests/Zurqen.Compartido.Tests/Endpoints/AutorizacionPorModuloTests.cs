using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.Builder;
using Zurqen.Compartido.Endpoints;

namespace Zurqen.Compartido.Tests.Endpoints;

/// <summary>RF-NUC-13: las rutas de un módulo que no es base exigen que esté activo, como política por nombre.</summary>
public sealed class AutorizacionPorModuloTests
{
    private sealed class Convenciones : IEndpointConventionBuilder
    {
        public List<Action<EndpointBuilder>> Lista { get; } = [];

        public void Add(Action<EndpointBuilder> convention) => Lista.Add(convention);
    }

    [Fact]
    public void Requerir_modulo_activo_agrega_la_politica_con_el_prefijo_y_la_clave()
    {
        var convenciones = new Convenciones();

        var regresado = convenciones.RequerirModuloActivo("comercial");
        var endpoint = new RouteEndpointBuilder(_ => Task.CompletedTask, RoutePatternFactory.Parse("/algo"), 0);
        convenciones.Lista.ForEach(c => c(endpoint));

        Assert.Same(convenciones, regresado);
        Assert.Equal("ModuloActivo:comercial", Assert.Single(endpoint.Metadata.OfType<IAuthorizeData>()).Policy);
        Assert.Empty(endpoint.Metadata.OfType<AuthorizationPolicy>());
    }

    [Theory]
    [InlineData("ModuloActivo:comercial", "comercial")]
    [InlineData("ModuloActivo:", null)]
    [InlineData("moduloactivo:comercial", null)]
    [InlineData("Permiso:VerFacturas", null)]
    public void Lee_la_clave_solo_de_una_politica_de_modulo(string politica, string? clave)
    {
        Assert.Equal(clave, AutorizacionPorModulo.ClaveDe(politica));
    }

    [Fact]
    public void El_requisito_guarda_la_clave()
    {
        Assert.Equal("comercial", new RequisitoDeModuloActivo("comercial").Clave);
        Assert.Equal(new RequisitoDeModuloActivo("comercial"), new RequisitoDeModuloActivo("comercial"));
    }
}
