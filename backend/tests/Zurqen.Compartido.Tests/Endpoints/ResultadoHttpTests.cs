using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Endpoints;

namespace Zurqen.Compartido.Tests.Endpoints;

public sealed class ResultadoHttpTests
{
    private sealed record ErrorDesconocido() : Error("?");

    [Fact]
    public void Un_exito_usa_la_respuesta_indicada()
    {
        Resultado<int> exito = 5;

        var respuesta = exito.AHttp(n => TypedResults.Ok(n * 2));

        Assert.Equal(10, Assert.IsType<Ok<int>>(respuesta).Value);
    }

    [Fact]
    public void La_validacion_es_400_con_los_errores_por_campo()
    {
        Resultado<int> fallo = ErrorDeValidacion.EnCampo("prefijo", "Es obligatorio.");

        var problema = Assert.IsType<ValidationProblem>(fallo.AHttp(n => TypedResults.Ok(n)));

        Assert.Equal(StatusCodes.Status400BadRequest, problema.StatusCode);
        Assert.Equal("Uno o más datos no son válidos.", problema.ProblemDetails.Title);
        Assert.Equal(["Es obligatorio."], problema.ProblemDetails.Errors["prefijo"]);
    }

    [Theory]
    [InlineData(nameof(ErrorDeConflicto), StatusCodes.Status409Conflict, "Conflicto")]
    [InlineData(nameof(ErrorNoEncontrado), StatusCodes.Status404NotFound, "No encontrado")]
    [InlineData(nameof(ErrorDeRegla), StatusCodes.Status422UnprocessableEntity, "Regla de negocio")]
    public void Cada_error_tiene_su_codigo_y_su_problem_details(string tipo, int estado, string titulo)
    {
        Error error = tipo switch
        {
            nameof(ErrorDeConflicto) => new ErrorDeConflicto("Ya existe."),
            nameof(ErrorNoEncontrado) => new ErrorNoEncontrado("No existe."),
            _ => new ErrorDeRegla("No se puede."),
        };

        var problema = Assert.IsType<ProblemHttpResult>(error.AHttp());

        Assert.Equal(estado, problema.StatusCode);
        Assert.Equal(titulo, problema.ProblemDetails.Title);
        Assert.Equal(error.Mensaje, problema.ProblemDetails.Detail);
    }

    [Fact]
    public void Un_error_sin_traduccion_es_un_error_de_programacion()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ErrorDesconocido().AHttp());
    }
}
