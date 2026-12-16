namespace Zurqen.Nucleo.Dominio.Usuarios;

/// <summary>Mensajes del segundo factor que ve la persona (RF-NUC-02); las pruebas los verifican tal cual.</summary>
public static class MensajesDeSegundoFactor
{
    public const string YaActivo = "Ya tienes activado el segundo factor.";

    public const string SinActivacion = "Primero inicia la activación del segundo factor para obtener el código QR.";

    public const string Obligatorio =
        "Tu función exige el segundo factor. Actívalo con una app de autenticación antes de continuar.";

    public const string CodigoIncorrecto = "El código no es correcto o ya se usó. Escribe el que muestra tu app ahora.";

    public const string CodigoDeRecuperacionIncorrecto = "El código de recuperación no es correcto o ya se usó.";

    public const string FormatoDeCodigo = "Escribe los 6 dígitos que muestra tu app de autenticación.";

    public const string FaltaCodigoDeRecuperacion = "Escribe uno de tus códigos de recuperación.";

    public const string InicioVencido =
        "Pasó demasiado tiempo desde que escribiste tu contraseña. Inicia sesión de nuevo.";
}
