using Zurqen.Nucleo.Dominio.Comun;

namespace Zurqen.Nucleo.Tests.Dominio;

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
        Assert.Throws<InvalidOperationException>(() => fallo.Valor);
    }
}
