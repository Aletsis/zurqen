using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Dominio.Productos;

/// <summary>
/// El precio unitario de un producto o servicio (RF-COM-03): en pesos, antes de impuestos. El SAT no admite conceptos en cero.
/// </summary>
public readonly record struct PrecioDeProducto
{
    public const int Enteros = 12;
    public const int Decimales = 6;

    private PrecioDeProducto(decimal valor) => Valor = valor;

    public decimal Valor { get; }

    /// <param name="texto">Admite comas de miles (<see cref="MontoEnTexto"/>).</param>
    public static Resultado<PrecioDeProducto> Crear(string? texto) =>
        MontoEnTexto.Leer(texto, Enteros, Decimales) is { } valor and > 0
            ? new PrecioDeProducto(valor)
            : ErrorDeValidacion.EnCampo(
                "precioUnitario",
                "El precio debe ser mayor que cero, con hasta 12 enteros y 6 decimales, por ejemplo 1,234.50.");
}
