namespace Zurqen.Compartido.Aplicacion;

/// <summary>Respuesta de un caso de uso que, si tiene éxito, no regresa datos (HTTP 204).</summary>
public sealed record SinContenido
{
    public static readonly SinContenido Valor = new();

    private SinContenido()
    {
    }
}
