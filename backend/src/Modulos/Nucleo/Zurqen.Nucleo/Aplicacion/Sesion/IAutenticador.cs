using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Sesion;

/// <summary>Verifica credenciales y abre o cierra la sesión del navegador (ASP.NET Core Identity, S1 D3).</summary>
public interface IAutenticador
{
    /// <summary>
    /// Verifica la contraseña y cuenta el intento para el bloqueo (RNF-SEG-04): 5 intentos fallidos bloquean la
    /// cuenta 15 minutos.
    /// </summary>
    Task<VerificacionDeCredenciales> VerificarAsync(string correo, string contrasena, CancellationToken ct);

    /// <summary>Emite (o renueva) la cookie de sesión de la persona en la empresa indicada.</summary>
    Task AbrirSesionAsync(Usuario usuario, Guid empresaId);

    Task CerrarSesionAsync();

    /// <summary>
    /// La contraseña fue correcta y falta el segundo factor (RF-NUC-02): recuerda por unos minutos a la persona y la
    /// empresa, sin darle todavía acceso a nada.
    /// </summary>
    Task AbrirInicioPendienteAsync(Usuario usuario, Guid empresaId);

    /// <summary>
    /// El inicio que espera el segundo factor, o null si no hay, ya venció o las credenciales cambiaron. Fija a la
    /// persona como usuario actual para que RLS deje leer y actualizar su fila.
    /// </summary>
    Task<InicioPendiente?> ObtenerInicioPendienteAsync(CancellationToken ct);

    /// <summary>Hasta cuándo está bloqueada la cuenta, o null si no lo está.</summary>
    Task<DateTimeOffset?> BloqueadaHastaAsync(Usuario usuario);

    /// <summary>Cuenta un código equivocado para el bloqueo (RNF-SEG-04); regresa la hora de desbloqueo si lo bloqueó.</summary>
    Task<DateTimeOffset?> RegistrarIntentoFallidoAsync(Usuario usuario);
}

/// <summary>Persona que ya escribió su contraseña y la empresa a la que entrará al dar su segundo factor.</summary>
public sealed record InicioPendiente(Usuario Usuario, Guid EmpresaId);

/// <summary>Resultado de verificar un correo y una contraseña.</summary>
public abstract record VerificacionDeCredenciales
{
    private VerificacionDeCredenciales()
    {
    }

    public sealed record Correctas(Usuario Usuario) : VerificacionDeCredenciales;

    /// <summary>El correo no existe o la contraseña no coincide: no se distingue a propósito.</summary>
    public sealed record Incorrectas : VerificacionDeCredenciales;

    /// <summary>La cuenta ya estaba bloqueada: no se verificó la contraseña.</summary>
    public sealed record Bloqueadas(DateTimeOffset Hasta) : VerificacionDeCredenciales;

    /// <summary>Este intento fallido bloqueó la cuenta (va a la bitácora).</summary>
    public sealed record RecienBloqueadas(Usuario Usuario, DateTimeOffset Hasta) : VerificacionDeCredenciales;
}
