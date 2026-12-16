using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Usuarios;

/// <summary>
/// Persona que entra a ZURQEN (RF-NUC-01). Es global: una persona y una contraseña para todas las empresas en que
/// tenga <see cref="Membresia"/> (S1, D4). Guarda el estado de sus credenciales sin depender de ASP.NET Core
/// Identity: el almacén de Identity en Infraestructura lo lee y lo cambia con estos métodos.
/// </summary>
public sealed class Usuario : Entidad
{
    public const int LongitudMaximaDelNombre = 200;

    private List<string> codigosDeRecuperacion = [];

    /// <summary>Para EF Core.</summary>
    private Usuario()
    {
        Correo = null!;
        Nombre = null!;
        SelloDeSeguridad = null!;
    }

    private Usuario(CorreoElectronico correo, string nombre)
    {
        Correo = correo;
        Nombre = nombre;
        SelloDeSeguridad = NuevoSello();
    }

    public CorreoElectronico Correo { get; private set; }

    public string Nombre { get; private set; }

    /// <summary>Una persona desactivada no puede iniciar sesión en ninguna empresa.</summary>
    public bool Activo { get; private set; } = true;

    /// <summary>Contraseña cifrada (nunca en claro). Null mientras no tenga una.</summary>
    public string? HashDeContrasena { get; private set; }

    /// <summary>Cambia cuando cambian las credenciales: invalida las sesiones abiertas.</summary>
    public string SelloDeSeguridad { get; private set; }

    /// <summary>La contraseña es temporal: al entrar, la persona solo puede cambiarla.</summary>
    public bool DebeCambiarContrasena { get; private set; }

    /// <summary>Intentos fallidos seguidos desde el último inicio de sesión correcto o desbloqueo (RNF-SEG-04).</summary>
    public int IntentosFallidos { get; private set; }

    /// <summary>Hasta cuándo está bloqueada la cuenta (UTC); null si no lo está.</summary>
    public DateTimeOffset? BloqueadoHasta { get; private set; }

    /// <summary>
    /// Clave TOTP del segundo factor, cifrada por Infraestructura (RF-NUC-02). Existe desde que se inicia la
    /// activación; solo vale para entrar cuando <see cref="SegundoFactorActivo"/> es verdadero.
    /// </summary>
    public string? ClaveDelAutenticador { get; private set; }

    public bool SegundoFactorActivo { get; private set; }

    /// <summary>Último paso de 30 segundos aceptado: un código ya usado no vuelve a servir (RFC 6238, sección 5.2).</summary>
    public long? UltimoPasoDelAutenticador { get; private set; }

    /// <summary>Cifrado de los códigos de recuperación que quedan sin usar; nunca se guardan en claro.</summary>
    public IReadOnlyList<string> CodigosDeRecuperacion => codigosDeRecuperacion;

    public static Resultado<Usuario> Crear(string? correo, string? nombre)
    {
        var correoValido = CorreoElectronico.Crear(correo);
        if (correoValido.Error is { } errorDeCorreo)
        {
            return errorDeCorreo;
        }

        var nombreLimpio = nombre?.Trim() ?? string.Empty;
        if (nombreLimpio.Length is 0 or > LongitudMaximaDelNombre)
        {
            return ErrorDeValidacion.EnCampo(
                "nombre", $"El nombre es obligatorio y admite hasta {LongitudMaximaDelNombre} caracteres.");
        }

        return new Usuario(correoValido.Valor, nombreLimpio);
    }

    /// <summary>
    /// Contraseña que genera ZURQEN al dar de alta o restablecer: la persona la cambia al entrar. Desbloquea la cuenta
    /// y cierra las sesiones abiertas.
    /// </summary>
    public void AsignarContrasenaTemporal(string hash)
    {
        EstablecerHash(hash);
        DebeCambiarContrasena = true;
        IntentosFallidos = 0;
        BloqueadoHasta = null;
        RenovarSello();
    }

    /// <summary>La persona eligió su propia contraseña: deja de ser temporal y se cierran sus otras sesiones.</summary>
    public void CambiarContrasena(string hash)
    {
        EstablecerHash(hash);
        DebeCambiarContrasena = false;
        RenovarSello();
    }

    /// <summary>Reemplaza el cifrado de la misma contraseña (por ejemplo, al subir las iteraciones del algoritmo).</summary>
    public void ActualizarCifrado(string hash) => EstablecerHash(hash);

    public void EstablecerSello(string sello)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sello);
        SelloDeSeguridad = sello;
    }

    public void RenovarSello() => SelloDeSeguridad = NuevoSello();

    /// <summary>Suma un intento fallido y regresa cuántos van.</summary>
    public int RegistrarIntentoFallido() => ++IntentosFallidos;

    public void ReiniciarIntentosFallidos() => IntentosFallidos = 0;

    public void BloquearHasta(DateTimeOffset? hasta) => BloqueadoHasta = hasta;

    public void Desactivar()
    {
        Activo = false;
        RenovarSello();
    }

    /// <summary>
    /// Guarda una clave nueva para activar el segundo factor; reemplaza la de una activación anterior sin terminar.
    /// Con el segundo factor ya activo no se cambia: primero hay que restablecerlo.
    /// </summary>
    public Resultado PrepararSegundoFactor(string claveCifrada)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveCifrada);
        if (SegundoFactorActivo)
        {
            return new ErrorDeConflicto(MensajesDeSegundoFactor.YaActivo);
        }

        ClaveDelAutenticador = claveCifrada;
        UltimoPasoDelAutenticador = null;
        return Resultado.Exito();
    }

    /// <summary>
    /// Activa el segundo factor con el paso del primer código correcto y los cifrados de los códigos de recuperación.
    /// Cierra las demás sesiones de la persona.
    /// </summary>
    public Resultado ActivarSegundoFactor(long paso, IEnumerable<string> cifradosDeRecuperacion)
    {
        if (SegundoFactorActivo)
        {
            return new ErrorDeConflicto(MensajesDeSegundoFactor.YaActivo);
        }

        if (ClaveDelAutenticador is null)
        {
            return new ErrorDeRegla(MensajesDeSegundoFactor.SinActivacion);
        }

        SegundoFactorActivo = true;
        UltimoPasoDelAutenticador = paso;
        codigosDeRecuperacion = cifradosDeRecuperacion.ToList();
        RenovarSello();
        return Resultado.Exito();
    }

    /// <summary>
    /// Acepta un código del paso indicado solo si es posterior al último aceptado: así un código no sirve dos veces.
    /// </summary>
    public bool UsarPasoDelAutenticador(long paso)
    {
        if (UltimoPasoDelAutenticador is { } ultimo && paso <= ultimo)
        {
            return false;
        }

        UltimoPasoDelAutenticador = paso;
        return true;
    }

    /// <summary>Gasta un código de recuperación (por su cifrado): cada uno sirve una sola vez.</summary>
    public bool UsarCodigoDeRecuperacion(string cifrado) => SegundoFactorActivo && codigosDeRecuperacion.Remove(cifrado);

    /// <summary>
    /// Quita el segundo factor (comando <c>restablecer-segundo-factor</c>): la persona lo vuelve a activar al entrar
    /// si su función lo exige. Cierra sus sesiones.
    /// </summary>
    public void RestablecerSegundoFactor()
    {
        ClaveDelAutenticador = null;
        SegundoFactorActivo = false;
        UltimoPasoDelAutenticador = null;
        codigosDeRecuperacion = [];
        RenovarSello();
    }

    private void EstablecerHash(string hash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hash);
        HashDeContrasena = hash;
    }

    private static string NuevoSello() => Guid.NewGuid().ToString("N");
}
