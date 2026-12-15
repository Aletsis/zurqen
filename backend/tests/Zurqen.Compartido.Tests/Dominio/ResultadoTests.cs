using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Tests.Dominio;

public sealed class ResultadoTests
{
    [Fact]
    public void Mapear_transforma_el_exito_y_propaga_el_error()
    {
        Resultado<int> exito = 2;
        Resultado<int> fallo = new ErrorDeRegla("no");

        Assert.Equal("2", exito.Mapear(n => n.ToString()).Valor);
        Assert.Same(fallo.Error, fallo.Mapear(n => n.ToString()).Error);
    }

    [Fact]
    public void Leer_el_valor_de_un_fallo_es_un_error_de_programacion()
    {
        Resultado<int> fallo = new ErrorNoEncontrado("no existe");

        Assert.False(fallo.EsExito);
        var ex = Assert.Throws<InvalidOperationException>(() => fallo.Valor);
        Assert.Contains("no existe", ex.Message);
    }

    [Fact]
    public void Un_exito_no_tiene_error()
    {
        Assert.True(Resultado.Exito().EsExito);
        Assert.Null(Resultado.Exito().Error);
        Assert.True(Resultado<string>.Exito("a").EsExito);
        Assert.Equal("a", Resultado<string>.Exito("a").Valor);
    }

    [Fact]
    public void Un_fallo_lleva_su_error()
    {
        var error = new ErrorDeConflicto("duplicado");

        Resultado sinValor = error;

        Assert.False(sinValor.EsExito);
        Assert.Same(error, sinValor.Error);
        Assert.Same(error, Resultado.Fallo(error).Error);
        Assert.Same(error, Resultado<int>.Fallo(error).Error);
    }

    [Fact]
    public void Un_fallo_sin_error_es_un_error_de_programacion()
    {
        Assert.Throws<ArgumentNullException>(() => Resultado.Fallo(null!));
        Assert.Throws<ArgumentNullException>(() => Resultado<int>.Fallo(null!));
    }
}
