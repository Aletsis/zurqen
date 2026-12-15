namespace Zurqen.Nucleo.Aplicacion.Sesion;

/// <summary>Mensajes de sesión que ve la persona; las pruebas los verifican tal cual.</summary>
public static class MensajesDeSesion
{
    /// <summary>Mismo mensaje si el correo no existe o la contraseña no coincide: no revela qué correos existen.</summary>
    public const string CredencialesIncorrectas = "El correo o la contraseña no son correctos.";

    public const string CuentaBloqueada =
        "Tu cuenta está bloqueada por demasiados intentos fallidos. Espera unos minutos y vuelve a intentarlo.";

    public const string CuentaDesactivada =
        "Tu cuenta está desactivada. Pide ayuda a quien administra los usuarios de tu empresa.";

    public const string SinEmpresa =
        "No tienes acceso activo a ninguna empresa. Pide ayuda a quien administra los usuarios de tu empresa.";

    public const string SesionNoValida = "Tu sesión ya no es válida. Inicia sesión de nuevo.";

    public const string ContrasenaTemporal = "Cambia tu contraseña temporal antes de continuar.";
}
