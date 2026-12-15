using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Tests.Dominio;

public sealed class ErrorTests
{
    [Fact]
    public void El_error_de_validacion_agrupa_los_mensajes_por_campo()
    {
        var error = ErrorDeValidacion.EnCampo("prefijo", "Es obligatorio.");

        Assert.Equal("Uno o más datos no son válidos.", error.Mensaje);
        Assert.Equal(["Es obligatorio."], error.Errores["prefijo"]);
        Assert.Single(error.Errores);
    }

    [Fact]
    public void Los_demas_errores_conservan_su_mensaje()
    {
        Assert.Equal("a", new ErrorDeConflicto("a").Mensaje);
        Assert.Equal("b", new ErrorNoEncontrado("b").Mensaje);
        Assert.Equal("c", new ErrorDeRegla("c").Mensaje);
    }
}
