namespace Zurqen.Facturacion.Dominio.Facturas;

/// <summary>
/// Lo que recibe una factura al emitirse. Si se corrige y se vuelve a emitir, conserva la serie y el folio.
/// </summary>
/// <param name="Serie">El prefijo de la serie de la que tomó su folio.</param>
/// <param name="Fecha">La hora local del lugar de expedición.</param>
/// <param name="LugarDeExpedicion">El código postal de la sucursal.</param>
/// <param name="Clave">
/// La Idempotency-Key con que se pidió: si llega otra vez la misma petición, se responde con esta factura.
/// </param>
public sealed record EmisionDeFactura(string Serie, long Folio, DateTime Fecha, string LugarDeExpedicion, string Clave)
{
    public const int LongitudMaximaDeClave = 100;

    /// <summary>Como se imprime: "F12".</summary>
    public string FolioCompleto => $"{Serie}{Folio}";
}
