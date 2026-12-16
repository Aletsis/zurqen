namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>Reloj que solo avanza cuando la prueba lo pide.</summary>
internal sealed class RelojFalso(DateTimeOffset ahora) : TimeProvider
{
    public DateTimeOffset Ahora { get; set; } = ahora;

    public override DateTimeOffset GetUtcNow() => Ahora;

    public void Avanzar(TimeSpan tiempo) => Ahora += tiempo;
}
