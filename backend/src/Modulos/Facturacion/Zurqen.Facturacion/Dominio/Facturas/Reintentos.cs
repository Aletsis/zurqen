namespace Zurqen.Facturacion.Dominio.Facturas;

/// <summary>Cada cuánto se insiste con el PAC cuando no contesta (RF-FAC-04).</summary>
public static class Reintentos
{
    /// <summary>Lo que da el SAT desde la fecha del CFDI para timbrarlo.</summary>
    public static TimeSpan Plazo => TimeSpan.FromHours(72);

    /// <summary>
    /// Lo que se reserva una factura para el Worker que la está mandando, así otro no la manda a la vez. Si se cae a la mitad,
    /// pasado este tiempo se vuelve a intentar.
    /// </summary>
    public static TimeSpan Reserva => TimeSpan.FromMinutes(2);

    /// <param name="intentos">Los que ya se hicieron, al menos uno.</param>
    public static TimeSpan Espera(int intentos) => intentos switch
    {
        <= 1 => TimeSpan.FromSeconds(30),
        2 => TimeSpan.FromMinutes(2),
        3 => TimeSpan.FromMinutes(10),
        4 => TimeSpan.FromMinutes(30),
        _ => TimeSpan.FromHours(1),
    };
}
