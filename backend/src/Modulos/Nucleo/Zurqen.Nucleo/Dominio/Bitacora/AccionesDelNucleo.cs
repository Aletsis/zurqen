namespace Zurqen.Nucleo.Dominio.Bitacora;

/// <summary>
/// Acciones que el Núcleo registra en la bitácora (RF-NUC-05). Las de otros módulos (CSD y e.firma en el S2, timbrado
/// en el S3, cancelación y pago de impuestos en el S5) las define cada módulo con el mismo formato.
/// </summary>
public static class AccionesDelNucleo
{
    public const string SesionIniciada = "sesion.iniciada";

    /// <summary>La cuenta quedó bloqueada por intentos fallidos de contraseña o de código (RNF-SEG-04).</summary>
    public const string CuentaBloqueada = "sesion.cuenta-bloqueada";

    public const string SegundoFactorActivado = "segundo-factor.activado";

    public const string SegundoFactorRestablecido = "segundo-factor.restablecido";

    /// <summary>Dirección cambió los permisos o el segundo factor obligatorio de una o varias funciones (RF-NUC-03).</summary>
    public const string PermisosCambiados = "permisos.cambiados";

    /// <summary>Alta de una persona en la empresa desde Configuración › Usuarios (RF-NUC-03).</summary>
    public const string UsuarioCreado = "usuario.creado";

    public const string FuncionesDeUsuarioCambiadas = "usuario.funciones-cambiadas";

    /// <summary>La persona perdió el acceso a la empresa y se cerraron sus sesiones.</summary>
    public const string UsuarioDesactivado = "usuario.desactivado";

    /// <summary>Se generó una contraseña temporal para la persona; la contraseña nunca va en la bitácora.</summary>
    public const string ContrasenaRestablecida = "usuario.contrasena-restablecida";

    /// <summary>Entidad de las acciones de sesión, segundo factor y usuarios: la persona.</summary>
    public const string EntidadUsuario = "usuario";

    /// <summary>Entidad de <see cref="PermisosCambiados"/>: los permisos de la empresa, que no tienen id propio.</summary>
    public const string EntidadPermisos = "permisos-de-funcion";
}
