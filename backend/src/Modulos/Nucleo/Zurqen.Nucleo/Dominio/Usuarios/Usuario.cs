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

    private void EstablecerHash(string hash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hash);
        HashDeContrasena = hash;
    }

    private static string NuevoSello() => Guid.NewGuid().ToString("N");
}
