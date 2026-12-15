using Zurqen.Compartido.Aplicacion;

namespace Zurqen.Compartido.Tests.Aplicacion;

public sealed class SinContenidoTests
{
    [Fact]
    public void Hay_un_solo_valor()
    {
        Assert.Same(SinContenido.Valor, SinContenido.Valor);
        Assert.NotNull(SinContenido.Valor);
    }
}
