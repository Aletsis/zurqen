using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Modulos;
using Zurqen.Nucleo.Infraestructura.Autenticacion;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Infraestructura;

/// <summary>RF-NUC-13: las rutas de un módulo inactivo responden 403 con su nombre, en la siguiente petición.</summary>
public sealed class ManejadorDeModuloActivoTests
{
    private readonly ReglasDeModulos reglas = new(
    [
        new ManifiestoDeModulo("nucleo", "Núcleo", "Base.", true, [], []),
        new ManifiestoDeModulo("comercial", "Comercial", "Clientes.", false, [], []),
    ]);

    private async Task<AuthorizationHandlerContext> Evaluar(string clave, params string[] activos)
    {
        var contexto = new AuthorizationHandlerContext([new RequisitoDeModuloActivo(clave)], new ClaimsPrincipal(), null);
        await new ManejadorDeModuloActivo(new ModulosActivosFijos(activos), reglas).HandleAsync(contexto);
        return contexto;
    }

    [Fact]
    public async Task Concede_si_el_modulo_esta_activo()
    {
        Assert.True((await Evaluar("comercial", "nucleo", "comercial")).HasSucceeded);
    }

    [Fact]
    public async Task Niega_un_modulo_inactivo_y_lo_nombra()
    {
        var contexto = await Evaluar("comercial", "nucleo");

        Assert.False(contexto.HasSucceeded);
        Assert.Equal(
            "El módulo Comercial no está activo en esta empresa. Pide a Dirección que lo active en Configuración › "
            + "Módulos.",
            Assert.Single(contexto.FailureReasons).Message);
    }

    [Fact]
    public async Task Un_modulo_que_el_host_no_compone_se_nombra_por_su_clave()
    {
        var contexto = await Evaluar("almacenes", "nucleo");

        Assert.StartsWith("El módulo almacenes no está activo", Assert.Single(contexto.FailureReasons).Message);
    }

    [Fact]
    public async Task La_politica_por_modulo_se_arma_sobre_la_predeterminada()
    {
        var predeterminada = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
        var proveedor = new ProveedorDePoliticas(Options.Create(new AuthorizationOptions { DefaultPolicy = predeterminada }));

        var politica = (await proveedor.GetPolicyAsync("ModuloActivo:comercial"))!;

        Assert.Equal([.. predeterminada.Requirements, new RequisitoDeModuloActivo("comercial")], politica.Requirements);
        Assert.Null(await proveedor.GetPolicyAsync("ModuloActivo:"));
    }
}
