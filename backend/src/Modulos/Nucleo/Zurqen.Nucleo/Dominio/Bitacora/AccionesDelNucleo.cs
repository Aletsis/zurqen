namespace Zurqen.Nucleo.Dominio.Bitacora;

/// <summary>
/// Acciones que el Núcleo registra en la bitácora (RF-NUC-05): todo movimiento que cambia datos o la sesión. Las de
/// otros módulos (timbrado en el S3, cancelación y pago de impuestos en el S5) las define cada módulo con el mismo
/// formato.
/// </summary>
public static class AccionesDelNucleo
{
    public const string SesionIniciada = "sesion.iniciada";

    /// <summary>La persona salió con el botón Cerrar sesión (no se registra una cookie que solo venció).</summary>
    public const string SesionCerrada = "sesion.cerrada";

    /// <summary>La cuenta quedó bloqueada por intentos fallidos de contraseña o de código (RNF-SEG-04).</summary>
    public const string CuentaBloqueada = "sesion.cuenta-bloqueada";

    /// <summary>Se generó una clave nueva para la app; la anterior pendiente deja de servir. Nunca lleva la clave.</summary>
    public const string ActivacionDelSegundoFactorIniciada = "segundo-factor.activacion-iniciada";

    public const string SegundoFactorActivado = "segundo-factor.activado";

    public const string SegundoFactorRestablecido = "segundo-factor.restablecido";

    /// <summary>Dirección cambió los permisos o el segundo factor obligatorio de una o varias funciones (RF-NUC-03).</summary>
    public const string PermisosCambiados = "permisos.cambiados";

    /// <summary>
    /// Dirección agregó una función propia (RF-NUC-03). Las tres acciones de funciones llevan su nombre, sus permisos y si
    /// exige segundo factor.
    /// </summary>
    public const string FuncionCreada = "funcion.creada";

    public const string FuncionRenombrada = "funcion.renombrada";

    public const string FuncionEliminada = "funcion.eliminada";

    /// <summary>Alta de una persona en la empresa desde Configuración › Usuarios (RF-NUC-03).</summary>
    public const string UsuarioCreado = "usuario.creado";

    /// <summary>
    /// Cambiaron el nombre, el número de empleado o las funciones de la persona (RF-NUC-11). Antes del PR 10 del S1 las
    /// funciones se registraban aparte, como <c>usuario.funciones-cambiadas</c>; esos registros se conservan.
    /// </summary>
    public const string UsuarioEditado = "usuario.editado";

    /// <summary>La persona perdió el acceso a la empresa y se cerraron sus sesiones.</summary>
    public const string UsuarioDesactivado = "usuario.desactivado";

    /// <summary>
    /// Se generó una contraseña temporal para la persona, desde Usuarios o con el comando de consola; la contraseña
    /// nunca va en la bitácora.
    /// </summary>
    public const string ContrasenaRestablecida = "usuario.contrasena-restablecida";

    /// <summary>La persona cambió su propia contraseña (también al cambiar la temporal).</summary>
    public const string ContrasenaCambiada = "usuario.contrasena-cambiada";

    /// <summary>Alta de la empresa y de su primera persona de Dirección (comando crear-empresa-inicial).</summary>
    public const string EmpresaCreada = "empresa.creada";

    /// <summary>Cambió un ajuste de la empresa, como el número de empleado obligatorio (RF-NUC-11).</summary>
    public const string AjustesDeEmpresaCambiados = "empresa.ajustes-cambiados";

    /// <summary>Cambió el RFC, la razón social, el régimen o el código postal de la empresa (RF-NUC-06).</summary>
    public const string DatosFiscalesCambiados = "empresa.datos-fiscales-cambiados";

    /// <summary>
    /// Se subió un logotipo (RF-NUC-10). Antes y después llevan su archivo, tipo y tamaño, no la imagen.
    /// </summary>
    public const string LogotipoCambiado = "empresa.logotipo-cambiado";

    /// <summary>Alta de una sucursal (RF-NUC-14). La "Matriz" va en <see cref="EmpresaCreada"/>.</summary>
    public const string SucursalCreada = "sucursal.creada";

    /// <summary>Cambió la clave, el nombre o el código postal de expedición de la sucursal.</summary>
    public const string SucursalEditada = "sucursal.editada";

    public const string SucursalActivada = "sucursal.activada";

    /// <summary>La sucursal dejó de operar; sus datos se conservan.</summary>
    public const string SucursalDesactivada = "sucursal.desactivada";

    /// <summary>
    /// La empresa subió su primer CSD (RF-NUC-07). Las cuatro acciones de certificados llevan su número, RFC y vigencia;
    /// nunca la llave ni la contraseña.
    /// </summary>
    public const string CsdRegistrado = "csd.registrado";

    public const string CsdReemplazado = "csd.reemplazado";

    /// <summary>La empresa subió su primera e.firma (RF-NUC-08).</summary>
    public const string EFirmaRegistrada = "efirma.registrada";

    public const string EFirmaReemplazada = "efirma.reemplazada";

    /// <summary>
    /// Alta de una serie de folios (RF-NUC-09). Tomar un folio no se registra aparte: lo lleva el documento que lo tomó.
    /// </summary>
    public const string SerieCreada = "serie.creada";

    /// <summary>Cambió el prefijo de una serie sin folios tomados.</summary>
    public const string SerieEditada = "serie.editada";

    public const string SerieActivada = "serie.activada";

    /// <summary>La serie dejó de dar folios; los que ya dio se conservan.</summary>
    public const string SerieDesactivada = "serie.desactivada";

    /// <summary>Cambió la serie predeterminada: antes lleva la que lo era y después la que quedó.</summary>
    public const string SeriePredeterminadaElegida = "serie.predeterminada-elegida";

    /// <summary>
    /// La empresa activó un módulo (RF-NUC-13). Antes y después llevan la clave, el nombre y si quedó activo.
    /// </summary>
    public const string ModuloActivado = "modulo.activado";

    /// <summary>La empresa desactivó un módulo; sus datos se conservan (RF-NUC-13).</summary>
    public const string ModuloDesactivado = "modulo.desactivado";

    /// <summary>Entidad de las acciones de sesión, segundo factor y usuarios: la persona.</summary>
    public const string EntidadUsuario = "usuario";

    public const string EntidadEmpresa = "empresa";

    public const string EntidadSucursal = "sucursal";

    /// <summary>Entidad de las acciones de CSD y e.firma.</summary>
    public const string EntidadCertificado = "certificado";

    public const string EntidadSerie = "serie";

    /// <summary>Entidad de las acciones de módulos; el id es el de su fila en <c>nucleo.modulos_de_empresa</c>.</summary>
    public const string EntidadModulo = "modulo";

    public const string EntidadFuncion = "funcion";

    /// <summary>Entidad de <see cref="PermisosCambiados"/>: los permisos de la empresa, que no tienen id propio.</summary>
    public const string EntidadPermisos = "permisos-de-funcion";
}
