using Zurqen.Facturacion.Dominio.Pac;

namespace Zurqen.Facturacion.Aplicacion.Pac;

/// <summary>Un PAC que se puede elegir en este servidor.</summary>
/// <param name="Sella">Si el sello lo pone él: el CSD se sube en su portal, no en ZURQEN.</param>
public sealed record ProveedorDePacDto(
    string Clave, string Nombre, IReadOnlyList<AmbienteDelPac> Ambientes, IReadOnlyList<FormaDeAcceso> FormasDeAcceso, bool Sella);

/// <summary>Por qué no se le manda nada al PAC.</summary>
public sealed record PausaDelPacDto(string Motivo, DateTimeOffset Desde);

/// <summary>La cuenta con la que se timbra. Nunca lleva el token ni la contraseña, ni cifrados (RNF-SEG-03).</summary>
/// <param name="Usuario">null si entra con token.</param>
/// <param name="Pausa">null si trabaja normal.</param>
public sealed record CuentaDePacDto(
    string Proveedor, AmbienteDelPac Ambiente, FormaDeAcceso Acceso, string? Usuario, PausaDelPacDto? Pausa)
{
    internal static CuentaDePacDto De(CuentaDePac c) =>
        new(
            c.Proveedor,
            c.Ambiente,
            c.Acceso,
            c.Usuario,
            c is { MotivoDePausa: { } motivo, PausadaEn: { } desde } ? new PausaDelPacDto(motivo, desde) : null);
}

/// <param name="Proveedores">Los que se pueden elegir.</param>
/// <param name="Cuenta">null si la empresa todavía no configura su PAC.</param>
public sealed record PacDto(IReadOnlyList<ProveedorDePacDto> Proveedores, CuentaDePacDto? Cuenta);

/// <summary>
/// El PAC como se captura. No es un record: su <c>ToString</c> escribiría la contraseña si alguien lo registrara (RNF-SEG-03).
/// </summary>
public sealed class PacCapturado
{
    /// <summary>La clave de uno de los PAC que ofrece el servidor.</summary>
    public string? Proveedor { get; init; }

    public AmbienteDelPac? Ambiente { get; init; }

    public FormaDeAcceso? Acceso { get; init; }

    /// <summary>Solo con UsuarioYContrasena.</summary>
    public string? Usuario { get; init; }

    /// <summary>El token o la contraseña. Vacío conserva el guardado, si lo demás no cambia.</summary>
    public string? Secreto { get; init; }
}

/// <summary>La cuenta en la bitácora (RF-NUC-05), sin nada secreto.</summary>
/// <param name="CredencialesNuevas">Si se guardó otro token u otra contraseña.</param>
public sealed record CuentaDePacEnBitacora(
    string Proveedor, AmbienteDelPac Ambiente, FormaDeAcceso Acceso, string? Usuario, bool CredencialesNuevas)
{
    internal static CuentaDePacEnBitacora? De(CuentaDePac? c, bool credencialesNuevas = false) =>
        c is null ? null : new(c.Proveedor, c.Ambiente, c.Acceso, c.Usuario, credencialesNuevas);
}
