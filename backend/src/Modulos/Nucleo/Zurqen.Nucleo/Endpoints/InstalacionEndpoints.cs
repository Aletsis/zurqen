using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Instalacion;

namespace Zurqen.Nucleo.Endpoints;

/// <summary>RNF-SEG-06: lo público de la instalación, para la pantalla de inicio de sesión.</summary>
internal static class InstalacionEndpoints
{
    public static void MapearInstalacion(this IEndpointRouteBuilder rutas)
    {
        rutas.MapGet("/instalacion", async (
                IManejador<ObtenerInstalacion, InstalacionDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new ObtenerInstalacion(), ct)).AHttp(TypedResults.Ok))
            .AllowAnonymous()
            .WithTags("Instalación")
            .WithName("ObtenerInstalacion")
            .WithSummary("Dice si en esta instalación se puede entrar con nombre de usuario.")
            .WithDescription(
                "Público: la pantalla de inicio lo lee antes de que alguien entre, para la etiqueta del campo. Solo en "
                + "una instalación dedicada se acepta nombre de usuario; en una compartida (SaaS) se entra con correo. "
                + "Lo decide la configuración del servidor (Zurqen:Instalacion), nunca la petición.")
            .Produces<InstalacionDto>();
    }
}
