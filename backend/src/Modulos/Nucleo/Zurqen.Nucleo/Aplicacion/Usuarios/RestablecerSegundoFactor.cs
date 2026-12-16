using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Aplicacion.SegundoFactor;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Usuarios;

/// <summary>
/// Quita el segundo factor de la persona con ese correo y cierra sus sesiones (comando
/// <c>restablecer-segundo-factor</c> del Worker, para quien perdió el teléfono y sus códigos de recuperación). Si su
/// función lo exige, ZURQEN le pedirá activarlo de nuevo al entrar. Queda en la
/// bitácora de la empresa a la que entra la persona (RF-NUC-05), así que debe tener una membresía activa. Desde la
/// pantalla, <see cref="RestablecerSegundoFactorDeUsuarioManejador"/> hace lo mismo con
/// <see cref="QuitarSegundoFactor"/>.
/// </summary>
public sealed record RestablecerSegundoFactor(string? Correo);

public sealed record SegundoFactorRestablecido(string Correo);

public sealed class RestablecerSegundoFactorManejador(
    IUsuariosRepositorio usuarios,
    IMembresiasRepositorio membresias,
    IActivacionDeEmpresa activacion,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo)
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

        var activas = await membresias.ListarActivasAsync(usuario.Id, ct);
        if (activas.Count == 0)
        {
            return new ErrorDeRegla(
                $"{correo.Valor.Valor} no tiene acceso activo a ninguna empresa: no hay bitácora donde registrar el "
                + "cambio, y sin acceso tampoco puede entrar.");
        }

        activacion.Activar(activas[0].EmpresaId);
        QuitarSegundoFactor.YRegistrar(usuario, bitacora);
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : new SegundoFactorRestablecido(correo.Valor.Valor);
    }
}

/// <summary>
/// El caso de uso que comparten la consola y Configuración › Usuarios (RF-NUC-02; S1, PR 8): quita el autenticador y
/// los códigos de recuperación, cierra las sesiones al renovar el sello y lo registra con antes y después (RF-NUC-05).
/// La bitácora es la de la empresa activa: quien llama ya la fijó.
/// </summary>
internal static class QuitarSegundoFactor
{
    public static void YRegistrar(Usuario usuario, IBitacora bitacora)
    {
        var antes = new EstadoDelSegundoFactor(usuario.SegundoFactorActivo, usuario.CodigosDeRecuperacion.Count);
        usuario.RestablecerSegundoFactor();
        bitacora.Registrar(
            AccionesDelNucleo.SegundoFactorRestablecido,
            AccionesDelNucleo.EntidadUsuario,
            usuario.Id,
            antes,
            new EstadoDelSegundoFactor(false, 0));
    }
}
