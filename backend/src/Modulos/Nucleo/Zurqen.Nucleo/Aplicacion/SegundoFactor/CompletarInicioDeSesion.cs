using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.SegundoFactor;

/// <summary>RF-NUC-02: al entrar, después de la contraseña, el código de la app.</summary>
public sealed record VerificarSegundoFactor(string? Codigo);

/// <summary>RF-NUC-02: al entrar sin el teléfono, uno de los códigos de recuperación (cada uno sirve una vez).</summary>
public sealed record UsarCodigoDeRecuperacion(string? Codigo);

public sealed class VerificarSegundoFactorManejador(CompletarInicioDeSesion completar, IAutenticadorTotp totp)
    : IManejador<VerificarSegundoFactor, SinContenido>
{
    public Task<Resultado<SinContenido>> ManejarAsync(VerificarSegundoFactor comando, CancellationToken ct)
    {
        if (CodigoDeAutenticador.Normalizar(comando.Codigo) is not { } codigo)
        {
            return Task.FromResult<Resultado<SinContenido>>(
                ErrorDeValidacion.EnCampo("codigo", MensajesDeSegundoFactor.FormatoDeCodigo));
        }

        return completar.CompletarAsync(
            usuario => usuario.ClaveDelAutenticador is { } clave
                && totp.Verificar(clave, codigo) is { } paso
                && usuario.UsarPasoDelAutenticador(paso),
            MensajesDeSegundoFactor.CodigoIncorrecto,
            MetodoDeInicio.Autenticador,
            ct);
    }
}

public sealed class UsarCodigoDeRecuperacionManejador(CompletarInicioDeSesion completar, ICodigosDeRecuperacion codigos)
    : IManejador<UsarCodigoDeRecuperacion, SinContenido>
{
    public Task<Resultado<SinContenido>> ManejarAsync(UsarCodigoDeRecuperacion comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.Codigo))
        {
            return Task.FromResult<Resultado<SinContenido>>(
                ErrorDeValidacion.EnCampo("codigo", MensajesDeSegundoFactor.FaltaCodigoDeRecuperacion));
        }

        var cifrado = codigos.Cifrar(comando.Codigo);
        return completar.CompletarAsync(
            usuario => usuario.UsarCodigoDeRecuperacion(cifrado),
            MensajesDeSegundoFactor.CodigoDeRecuperacionIncorrecto,
            MetodoDeInicio.CodigoDeRecuperacion,
            ct);
    }
}

/// <summary>
/// Termina un inicio de sesión que espera el segundo factor. Un código equivocado cuenta para el mismo bloqueo que
/// una contraseña equivocada (RNF-SEG-04); el contador se reinicia solo cuando el código es correcto. El inicio y el
/// bloqueo van a la bitácora (RF-NUC-05).
/// </summary>
public sealed class CompletarInicioDeSesion(
    IAutenticador autenticador,
    IMembresiasRepositorio membresias,
    IUnidadDeTrabajo unidadDeTrabajo,
    BitacoraDeSesion bitacora)
{
    public async Task<Resultado<SinContenido>> CompletarAsync(
        Func<Usuario, bool> comprobar, string mensajeSiFalla, MetodoDeInicio metodo, CancellationToken ct)
    {
        if (await autenticador.ObtenerInicioPendienteAsync(ct) is not { Usuario: var usuario, EmpresaId: var empresaId })
        {
            return new ErrorDeAutenticacion(MensajesDeSegundoFactor.InicioVencido);
        }

        if (await autenticador.BloqueadaHastaAsync(usuario) is { } bloqueada)
        {
            return new ErrorDeBloqueo(MensajesDeSesion.CuentaBloqueada, bloqueada);
        }

        if (!usuario.SegundoFactorActivo || !comprobar(usuario))
        {
            if (await autenticador.RegistrarIntentoFallidoAsync(usuario) is not { } hasta)
            {
                return ErrorDeValidacion.EnCampo("codigo", mensajeSiFalla);
            }

            var registrado = await bitacora.RegistrarBloqueoAsync(
                usuario, empresaId, hasta, MotivoDeBloqueo.CodigoDelSegundoFactor, ct);
            return registrado.Error ?? new ErrorDeBloqueo(MensajesDeSesion.CuentaBloqueada, hasta);
        }

        // Pudieron desactivarla en los minutos entre la contraseña y el código.
        if (!usuario.Activo)
        {
            return new ErrorDeAcceso(MensajesDeSesion.CuentaDesactivada);
        }

        if (await membresias.ObtenerAsync(empresaId, usuario.Id, ct) is not { Activa: true })
        {
            return new ErrorDeAcceso(MensajesDeSesion.SinEmpresa);
        }

        usuario.ReiniciarIntentosFallidos();
        bitacora.RegistrarInicio(usuario, empresaId, metodo);
        if ((await unidadDeTrabajo.GuardarCambiosAsync(ct)).Error is { } error)
        {
            return error;
        }

        await autenticador.AbrirSesionAsync(usuario, empresaId);
        return SinContenido.Valor;
    }
}
