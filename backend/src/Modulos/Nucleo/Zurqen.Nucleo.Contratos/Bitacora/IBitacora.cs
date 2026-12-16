namespace Zurqen.Nucleo.Contratos.Bitacora;

/// <summary>
/// Bitácora inmutable de acciones sensibles (RF-NUC-05, RNF-CUM-01; S1, D7). El registro se agrega a la transacción
/// del cambio: se guarda con él o no se guarda.
/// </summary>
public interface IBitacora
{
    /// <summary>
    /// Agrega un registro en la empresa activa. Quién lo hizo, desde qué IP y cuándo salen del contexto de la petición,
    /// no del llamador. <paramref name="antes"/> y <paramref name="despues"/> se guardan como JSON en el momento de la
    /// llamada, sin las propiedades marcadas con <see cref="SecretoAttribute"/>; los datos con secretos se pasan como
    /// tipos con nombre (un tipo anónimo no se puede marcar).
    /// </summary>
    /// <param name="accion">Qué pasó, por ejemplo <c>sesion.iniciada</c>; hasta 100 caracteres.</param>
    /// <param name="entidad">Sobre qué tipo de dato, por ejemplo <c>usuario</c>; hasta 100 caracteres.</param>
    /// <param name="entidadId">Id del dato, si lo tiene.</param>
    void Registrar(string accion, string entidad, Guid? entidadId, object? antes = null, object? despues = null);
}
