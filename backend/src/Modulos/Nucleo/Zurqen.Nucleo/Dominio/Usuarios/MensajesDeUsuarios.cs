namespace Zurqen.Nucleo.Dominio.Usuarios;

/// <summary>Mensajes de Configuración › Usuarios que ve la persona (RF-NUC-03); las pruebas los verifican tal cual.</summary>
public static class MensajesDeUsuarios
{
    public const string NoExiste = "Esa persona no existe en la empresa.";

    public const string CorreoRegistrado =
        "Ya existe una persona con ese correo. Por ahora cada persona puede pertenecer a una sola empresa.";

    public const string SoloDireccion = "Solo alguien con la función de Dirección puede dar, quitar o cambiar a Dirección.";

    public const string NoPuedesQuitarteDireccion =
        "No puedes quitarte la función de Dirección. Pídeselo a otra persona de Dirección.";

    public const string NoPuedesDesactivarte = "No puedes desactivar tu propio acceso.";

    public const string NoPuedesRestablecerTuContrasena =
        "No puedes restablecer tu propia contraseña desde aquí. Cámbiala desde tu sesión.";

    public const string NoPuedesRestablecerTuSegundoFactor =
        "No puedes restablecer tu propio segundo factor. Si perdiste tu teléfono, usa un código de recuperación o "
        + "pídeselo a otra persona que administre usuarios.";

    public const string Desactivada = "Esa persona está desactivada.";

    public const string DeOtraEmpresa =
        "Esa persona también pertenece a otra empresa: su contraseña solo se puede restablecer desde la consola.";

    public const string SegundoFactorDeOtraEmpresa =
        "Esa persona también pertenece a otra empresa: su segundo factor solo se puede restablecer desde la consola.";

    /// <summary>Comandos de consola sobre alguien sin membresía activa: no hay bitácora donde registrarlo.</summary>
    public static string SinAccesoParaLaConsola(string correo) =>
        $"{correo} no tiene acceso activo a ninguna empresa: no hay bitácora donde registrar el cambio, y sin acceso "
        + "tampoco puede entrar.";

    public const string NumeroDeEmpleadoObligatorio = "El número de empleado es obligatorio en esta empresa.";

    public const string NumeroDeEmpleadoInvalido =
        "El número de empleado admite hasta 20 letras, números o guiones, por ejemplo E-0042.";

    public const string NumeroDeEmpleadoRepetido =
        "Ya hay otra persona con ese número de empleado en la empresa (puede estar desactivada).";

    public const string AltaSimultanea =
        "Alguien más dio de alta al mismo tiempo a una persona con ese correo o ese número de empleado. Revisa la lista "
        + "y vuelve a intentarlo.";

    public const string CambioSimultaneo = "Alguien más cambió a esta persona al mismo tiempo. Vuelve a intentarlo.";
}
