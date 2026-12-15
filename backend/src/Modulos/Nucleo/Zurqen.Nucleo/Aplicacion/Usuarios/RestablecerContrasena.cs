using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Usuarios;

/// <summary>
/// Genera una contraseña temporal para la persona con ese correo, la desbloquea y cierra sus sesiones (comando
/// <c>restablecer-contrasena</c> del Worker, para cuando la única persona de Dirección olvida la suya).
/// </summary>
public sealed record RestablecerContrasena(string? Correo);

public sealed record ContrasenaRestablecida(string Correo, string ContrasenaTemporal);

public sealed class RestablecerContrasenaManejador(
    IUsuariosRepositorio usuarios,
    IContrasenas contrasenas,
    IGeneradorDeContrasenas generador,
    IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<RestablecerContrasena, ContrasenaRestablecida>
{
    public async Task<Resultado<ContrasenaRestablecida>> ManejarAsync(RestablecerContrasena comando, CancellationToken ct)
    {
        var correo = CorreoElectronico.Crear(comando.Correo);
        if (correo.Error is { } invalido)
        {
            return invalido;
        }

        if (await usuarios.ObtenerParaInicioDeSesionAsync(correo.Valor, ct) is not { } usuario)
        {
            return new ErrorNoEncontrado($"No existe una persona con el correo {correo.Valor}.");
        }

        var contrasenaTemporal = generador.Generar();
        usuario.AsignarContrasenaTemporal(contrasenas.Cifrar(usuario, contrasenaTemporal));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : new ContrasenaRestablecida(correo.Valor.Valor, contrasenaTemporal);
    }
}
