namespace Zurqen.Nucleo.Contratos.Modulos;

/// <summary>
/// Lo registra el módulo que puede tener trabajo a medias, para que no lo desactiven mientras tanto (RF-NUC-13): por ejemplo,
/// facturas que el PAC todavía no contesta. El Núcleo les pregunta a los del módulo que se quiere desactivar, sin conocerlos.
/// </summary>
public interface IRevisionAlDesactivar
{
    /// <summary>La clave del módulo que responde.</summary>
    string Modulo { get; }

    /// <summary>
    /// Por qué no se puede desactivar ahora en la empresa activa, en palabras de quien lo intenta; null si se puede. Corre en la
    /// transacción que lo desactiva: los candados que tome duran hasta guardar.
    /// </summary>
    Task<string?> MotivoAsync(CancellationToken ct);
}
