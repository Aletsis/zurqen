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

    [Fact]
    public void Unir_junta_los_errores_de_validacion_por_campo_e_ignora_los_demas()
    {
        var unido = ErrorDeValidacion.Unir(
            ErrorDeValidacion.EnCampo("correo", "Mal correo."),
            null,
            new ErrorDeConflicto("Ignorado."),
            new ErrorDeValidacion(new Dictionary<string, string[]> { ["correo"] = ["Otro."], ["nombre"] = ["Falta."] }));

        Assert.NotNull(unido);
        Assert.Equal(["correo", "nombre"], unido.Errores.Keys);
        Assert.Equal(["Mal correo.", "Otro."], unido.Errores["correo"]);
        Assert.Equal(["Falta."], unido.Errores["nombre"]);
    }

    [Fact]
    public void Unir_sin_errores_de_validacion_es_null()
    {
        Assert.Null(ErrorDeValidacion.Unir(null, new ErrorDeRegla("Otra cosa.")));
        Assert.Null(ErrorDeValidacion.Unir());
    }

    [Fact]
    public void Dentro_pone_cada_campo_dentro_del_objeto()
    {
        var error = ErrorDeValidacion.Unir(
            ErrorDeValidacion.EnCampo("calle", "Falta la calle."),
            ErrorDeValidacion.EnCampo("colonia", "Falta la colonia."))!;

        var dentro = error.Dentro("domicilio");

        Assert.Equal(["domicilio.calle", "domicilio.colonia"], dentro.Errores.Keys);
        Assert.Equal(["Falta la calle."], dentro.Errores["domicilio.calle"]);
        Assert.Equal(["Falta la colonia."], dentro.Errores["domicilio.colonia"]);
    }
}
