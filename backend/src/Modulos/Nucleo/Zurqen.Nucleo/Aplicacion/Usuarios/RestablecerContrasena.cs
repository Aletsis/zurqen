using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Usuarios;

/// <summary>
/// Genera una contraseña temporal para la persona con ese correo, la desbloquea y cierra sus sesiones (comando
/// <c>restablecer-contrasena</c> del Worker, para cuando la única persona de Dirección olvida la suya). Queda en la
/// bitácora de la empresa a la que entra la persona (RF-NUC-05), así que debe tener una membresía activa, como en
/// <see cref="RestablecerSegundoFactorManejador"/>.
/// </summary>
public sealed record RestablecerContrasena(string? Correo);

public sealed record ContrasenaRestablecida(string Correo, string ContrasenaTemporal);

public sealed class RestablecerContrasenaManejador(
    IUsuariosRepositorio usuarios,
    IMembresiasRepositorio membresias,
    IActivacionDeEmpresa activacion,
    IContrasenas contrasenas,
    IGeneradorDeContrasenas generador,
    IBitacora bitacora,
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

        var activas = await membresias.ListarActivasAsync(usuario.Id, ct);
        if (activas.Count == 0)
        {
            return new ErrorDeRegla(MensajesDeUsuarios.SinAccesoParaLaConsola(correo.Valor.Valor));
        }

        var antes = new ContrasenaEnBitacora(usuario.DebeCambiarContrasena, usuario.BloqueadoHasta);
        var contrasenaTemporal = generador.Generar();
        usuario.AsignarContrasenaTemporal(contrasenas.Cifrar(usuario, contrasenaTemporal));
        activacion.Activar(activas[0].EmpresaId);
        bitacora.Registrar(
            AccionesDelNucleo.ContrasenaRestablecida,
            AccionesDelNucleo.EntidadUsuario,
            usuario.Id,
            antes,
            new ContrasenaEnBitacora(Temporal: true, BloqueadaHasta: null));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : new ContrasenaRestablecida(correo.Valor.Valor, contrasenaTemporal);
    }
}
