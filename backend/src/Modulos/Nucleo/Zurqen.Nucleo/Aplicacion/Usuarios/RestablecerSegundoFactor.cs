using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Usuarios;

/// <summary>
/// Quita el segundo factor de la persona con ese correo y cierra sus sesiones (comando
/// <c>restablecer-segundo-factor</c> del Worker, para quien perdió el teléfono y sus códigos de recuperación). Si su
/// función lo exige, ZURQEN le pedirá activarlo de nuevo al entrar. La pantalla para hacerlo llega en el S2.
/// </summary>
public sealed record RestablecerSegundoFactor(string? Correo);

public sealed record SegundoFactorRestablecido(string Correo);

public sealed class RestablecerSegundoFactorManejador(IUsuariosRepositorio usuarios, IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<RestablecerSegundoFactor, SegundoFactorRestablecido>
{
    public async Task<Resultado<SegundoFactorRestablecido>> ManejarAsync(
        RestablecerSegundoFactor comando, CancellationToken ct)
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

        usuario.RestablecerSegundoFactor();
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : new SegundoFactorRestablecido(correo.Valor.Valor);
    }
}
