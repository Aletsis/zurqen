using Zurqen.Compartido.Aplicacion;

namespace Zurqen.Compartido.Tests.Aplicacion;

public sealed class FechaDeMexicoTests
{
    [Theory]
    [InlineData(5, 59, "2026-12-31")]
    [InlineData(6, 0, "2027-01-01")]
    public void Hoy_es_la_fecha_del_centro_de_Mexico(int hora, int minuto, string esperada)
    {
        var reloj = new RelojFijo(new DateTimeOffset(2027, 1, 1, hora, minuto, 0, TimeSpan.Zero));

        Assert.Equal(DateOnly.Parse(esperada), FechaDeMexico.Hoy(reloj));
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}
