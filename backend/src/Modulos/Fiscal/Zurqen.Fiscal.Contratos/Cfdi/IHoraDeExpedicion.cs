namespace Zurqen.Fiscal.Contratos.Cfdi;

/// <summary>La fecha de un CFDI es la hora local del código postal donde se expide (RF-FAC-02).</summary>
public interface IHoraDeExpedicion
{
    /// <summary>
    /// Qué hora es ahora en ese código postal, sin fracciones de segundo, con el huso horario y el horario de verano de
    /// <c>c_CodigoPostal</c>. null si el código postal no está vigente en el catálogo.
    /// </summary>
    Task<DateTime?> AhoraAsync(string codigoPostal, CancellationToken ct);
}
