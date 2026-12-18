using System.Reflection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Zurqen.Compartido.Endpoints;

namespace Zurqen.Compartido.Tests.Endpoints;

/// <summary>Las respuestas de error que escribe ASP.NET Core por su cuenta salen en español (PR 9 del S1).</summary>
public sealed class ProblemasEnEspanolTests
{
    private static ProblemDetails Traducido(int? estado, string? titulo, string? detalle = null)
    {
        var problema = new ProblemDetails { Status = estado, Title = titulo, Detail = detalle };
        ProblemasEnEspanol.Traducir(new ProblemDetailsContext { HttpContext = new DefaultHttpContext(), ProblemDetails = problema });
        return problema;
    }

    [Theory]
    [InlineData(400, "Bad Request", "Petición mal formada", ProblemasEnEspanol.PeticionMalFormada)]
    [InlineData(404, "Not Found", "No encontrado", ProblemasEnEspanol.RutaInexistente)]
    [InlineData(405, "Method Not Allowed", "Método no permitido", ProblemasEnEspanol.MetodoNoPermitido)]
    [InlineData(413, "Content Too Large", "Petición demasiado grande", ProblemasEnEspanol.PeticionDemasiadoGrande)]
    [InlineData(415, "Unsupported Media Type", "Tipo de contenido no admitido", ProblemasEnEspanol.TipoNoAdmitido)]
    [InlineData(500, "An error occurred while processing your request.", "Error del servidor", ProblemasEnEspanol.ErrorInesperado)]
    public void Traduce_el_titulo_del_framework_y_agrega_el_detalle(int estado, string ingles, string titulo, string detalle)
    {
        var problema = Traducido(estado, ingles);

        Assert.Equal(titulo, problema.Title);
        Assert.Equal(detalle, problema.Detail);
        Assert.Equal(estado, problema.Status);
    }

    [Fact]
    public void Un_problema_propio_con_detalle_no_cambia()
    {
        var problema = Traducido(404, "Not Found", "La serie no existe.");

        Assert.Equal("Not Found", problema.Title);
        Assert.Equal("La serie no existe.", problema.Detail);
    }

    [Fact]
    public void Un_problema_propio_sin_detalle_pero_con_su_titulo_no_cambia()
    {
        // Así son los 400 de validación: título propio, errores por campo y sin detalle.
        var problema = Traducido(400, "Revisa los datos.");

        Assert.Equal("Revisa los datos.", problema.Title);
        Assert.Null(problema.Detail);
    }

    [Theory]
    [InlineData(409, "Conflict")]
    [InlineData(null, "Bad Request")]
    public void Sin_traduccion_para_el_codigo_no_cambia(int? estado, string titulo)
    {
        var problema = Traducido(estado, titulo);

        Assert.Equal(titulo, problema.Title);
        Assert.Null(problema.Detail);
    }

    private enum Color { Rojo, Verde }

    private static void Endpoint(Color color, Color? opcional, int limite)
    {
    }

    private sealed class ExcepcionManejada(Endpoint endpoint) : IExceptionHandlerFeature
    {
        public Exception Error => new BadHttpRequestException("x");

        public Endpoint? Endpoint => endpoint;
    }

    /// <param name="endpoint">En la petición (como en el endpoint mismo) o en la excepción (como en el manejador de
    /// excepciones, que quita el endpoint de la petición).</param>
    private static ProblemDetails ConExcepcion(string mensaje, string endpoint = "peticion")
    {
        var http = new DefaultHttpContext();
        var metodo = typeof(ProblemasEnEspanolTests).GetMethod(nameof(Endpoint), BindingFlags.NonPublic | BindingFlags.Static)!;
        var delEndpoint = new Endpoint(null, new EndpointMetadataCollection(metodo), "prueba");
        if (endpoint == "peticion")
        {
            http.SetEndpoint(delEndpoint);
        }
        else if (endpoint == "excepcion")
        {
            http.Features.Set<IExceptionHandlerFeature>(new ExcepcionManejada(delEndpoint));
        }

        var problema = new ProblemDetails { Status = 400, Title = "Bad Request" };
        ProblemasEnEspanol.Traducir(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = problema,
            Exception = new BadHttpRequestException(mensaje),
        });
        return problema;
    }

    [Theory]
    [InlineData("color", "Morado", "\"Morado\" no es un valor válido para color. Usa uno de estos: Rojo, Verde.")]
    [InlineData("opcional", "", "\"\" no es un valor válido para opcional. Usa uno de estos: Rojo, Verde.")]
    [InlineData("limite", "x", "\"x\" no es un valor válido para limite.")]
    [InlineData("otro", "x", "\"x\" no es un valor válido para otro.")]
    public void Un_parametro_con_un_valor_de_otro_tipo_dice_cual_es(string nombre, string valor, string mensaje)
    {
        var problema = ConExcepcion($"Failed to bind parameter \"Tipo {nombre}\" from \"{valor}\".");

        Assert.Equal("Petición mal formada", problema.Title);
        Assert.Equal(mensaje, problema.Detail);
        var errores = Assert.IsType<Dictionary<string, string[]>>(problema.Extensions["errors"]);
        Assert.Equal([mensaje], Assert.Single(errores, e => e.Key == nombre).Value);
    }

    [Fact]
    public void Sin_endpoint_dice_el_parametro_sin_valores()
    {
        var problema = ConExcepcion("Failed to bind parameter \"Color color\" from \"Morado\".", endpoint: "ninguno");

        Assert.Equal("\"Morado\" no es un valor válido para color.", problema.Detail);
    }

    [Fact]
    public void En_el_manejador_de_excepciones_lee_el_endpoint_de_la_excepcion()
    {
        var problema = ConExcepcion("Failed to bind parameter \"Color color\" from \"Morado\".", endpoint: "excepcion");

        Assert.Equal("\"Morado\" no es un valor válido para color. Usa uno de estos: Rojo, Verde.", problema.Detail);
    }

    [Theory]
    [InlineData("Failed to read parameter \"Serie serie\" from the request body as JSON.")]
    [InlineData("Failed to bind parameter \"Color color\" from \"Morado\". Y algo más")]
    public void Otra_peticion_mal_formada_usa_el_mensaje_general(string mensaje)
    {
        var problema = ConExcepcion(mensaje);

        Assert.Equal("Petición mal formada", problema.Title);
        Assert.Equal(ProblemasEnEspanol.PeticionMalFormada, problema.Detail);
        Assert.False(problema.Extensions.ContainsKey("errors"));
    }

    [Fact]
    public void Se_registra_como_personalizacion_de_ProblemDetails()
    {
        var servicios = new ServiceCollection().AgregarProblemasEnEspanol();

        using var proveedor = servicios.BuildServiceProvider();
        var opciones = proveedor.GetRequiredService<IOptions<ProblemDetailsOptions>>().Value;
        var problema = new ProblemDetails { Status = 404, Title = "Not Found" };
        opciones.CustomizeProblemDetails!(new ProblemDetailsContext { HttpContext = new DefaultHttpContext(), ProblemDetails = problema });

        Assert.Equal("No encontrado", problema.Title);
        Assert.NotNull(proveedor.GetService<IProblemDetailsService>());
        // Fuera de Development también llega la excepción, para explicar el parámetro.
        Assert.True(proveedor.GetRequiredService<IOptions<RouteHandlerOptions>>().Value.ThrowOnBadRequest);
    }
}
