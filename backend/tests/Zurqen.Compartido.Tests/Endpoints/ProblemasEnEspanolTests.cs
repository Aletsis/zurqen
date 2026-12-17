using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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
    }
}
