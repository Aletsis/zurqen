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
}

/// <summary>Resultado de verificar un correo y una contraseña.</summary>
public abstract record VerificacionDeCredenciales
{
    private VerificacionDeCredenciales()
    {
    }

    public sealed record Correctas(Usuario Usuario) : VerificacionDeCredenciales;

    /// <summary>El correo no existe o la contraseña no coincide: no se distingue a propósito.</summary>
    public sealed record Incorrectas : VerificacionDeCredenciales;

    public sealed record Bloqueadas(DateTimeOffset Hasta) : VerificacionDeCredenciales;
}
