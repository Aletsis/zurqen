using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Endpoints;

namespace Zurqen.Compartido.Tests.Endpoints;

public sealed class RespuestasDeAutorizacionTests
{
    private static readonly AuthorizationPolicy Politica =
        new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();

    private static DefaultHttpContext Contexto()
    {
        var servicios = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        return new DefaultHttpContext { RequestServices = servicios, Response = { Body = new MemoryStream() } };
    }

    private static async Task<JsonElement> Cuerpo(HttpContext contexto)
    {
        contexto.Response.Body.Position = 0;
        return await JsonSerializer.DeserializeAsync<JsonElement>(contexto.Response.Body);
    }

    [Fact]
    public async Task Sin_sesion_responde_401_en_espanol()
    {
        var contexto = Contexto();

        await new RespuestasDeAutorizacion().HandleAsync(_ => Task.CompletedTask, contexto, Politica,
            PolicyAuthorizationResult.Challenge());

        var cuerpo = await Cuerpo(contexto);
        Assert.Equal(StatusCodes.Status401Unauthorized, contexto.Response.StatusCode);
        Assert.Equal("Sesión requerida", cuerpo.GetProperty("title").GetString());
        Assert.Equal("Inicia sesión para continuar.", cuerpo.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Sin_permiso_responde_403_con_el_motivo_del_requisito()
    {
        var contexto = Contexto();
        var falla = AuthorizationFailure.Failed(
            [new AuthorizationFailureReason(new PassThroughAuthorizationHandler(), "Cambia tu contraseña.")]);

        await new RespuestasDeAutorizacion().HandleAsync(_ => Task.CompletedTask, contexto, Politica,
            PolicyAuthorizationResult.Forbid(falla));

        var cuerpo = await Cuerpo(contexto);
        Assert.Equal(StatusCodes.Status403Forbidden, contexto.Response.StatusCode);
        Assert.Equal("Acceso denegado", cuerpo.GetProperty("title").GetString());
        Assert.Equal("Cambia tu contraseña.", cuerpo.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Sin_motivo_responde_403_con_el_mensaje_generico()
    {
        var contexto = Contexto();

        await new RespuestasDeAutorizacion().HandleAsync(_ => Task.CompletedTask, contexto, Politica,
            PolicyAuthorizationResult.Forbid());

        var cuerpo = await Cuerpo(contexto);
        Assert.Equal(StatusCodes.Status403Forbidden, contexto.Response.StatusCode);
        Assert.Equal("No tienes permiso para realizar esta acción.", cuerpo.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Con_permiso_sigue_a_la_siguiente_etapa()
    {
        var contexto = Contexto();
        var siguio = false;

        await new RespuestasDeAutorizacion().HandleAsync(
            _ =>
            {
                siguio = true;
                return Task.CompletedTask;
            },
            contexto,
            Politica,
            PolicyAuthorizationResult.Success());

        Assert.True(siguio);
        Assert.Equal(StatusCodes.Status200OK, contexto.Response.StatusCode);
    }
}
