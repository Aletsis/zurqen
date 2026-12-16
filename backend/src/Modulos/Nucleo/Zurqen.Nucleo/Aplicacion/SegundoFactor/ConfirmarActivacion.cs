using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.SegundoFactor;

/// <summary>RF-NUC-02: con el primer código de la app, el segundo factor queda activo.</summary>
public sealed record ConfirmarActivacion(string? Codigo);

/// <summary>Los 10 códigos de recuperación en claro: se muestran esta única vez.</summary>
public sealed record ActivacionConfirmada(IReadOnlyList<string> CodigosDeRecuperacion);

public sealed class ConfirmarActivacionManejador(
    IUsuarioActual usuarioActual,
    IEmpresaActual empresaActual,
    IUsuariosRepositorio usuarios,
    IAutenticadorTotp totp,
    ICodigosDeRecuperacion recuperacion,
    IUnidadDeTrabajo unidadDeTrabajo,
    IAutenticador autenticador,
    IBitacora bitacora)
    : IManejador<ConfirmarActivacion, ActivacionConfirmada>
{
    public async Task<Resultado<ActivacionConfirmada>> ManejarAsync(ConfirmarActivacion comando, CancellationToken ct)
    {
        if (usuarioActual.UsuarioId is not { } usuarioId
            || empresaActual.EmpresaId is not { } empresaId
            || await usuarios.ObtenerAsync(usuarioId, ct) is not { Activo: true } usuario)
        {
            return new ErrorDeAutenticacion(MensajesDeSesion.SesionNoValida);
        }

        if (CodigoDeAutenticador.Normalizar(comando.Codigo) is not { } codigo)
        {
            return ErrorDeValidacion.EnCampo("codigo", MensajesDeSegundoFactor.FormatoDeCodigo);
        }

        if (usuario.SegundoFactorActivo)
        {
            return new ErrorDeConflicto(MensajesDeSegundoFactor.YaActivo);
        }

        if (usuario.ClaveDelAutenticador is not { } clave)
        {
            return new ErrorDeRegla(MensajesDeSegundoFactor.SinActivacion);
        }

        if (totp.Verificar(clave, codigo) is not { } paso)
        {
            return ErrorDeValidacion.EnCampo("codigo", MensajesDeSegundoFactor.CodigoIncorrecto);
        }

        var codigos = recuperacion.Generar();
        usuario.ActivarSegundoFactor(paso, codigos.Select(recuperacion.Cifrar));
        bitacora.Registrar(
            AccionesDelNucleo.SegundoFactorActivado,
            AccionesDelNucleo.EntidadUsuario,
            usuario.Id,
            antes: new EstadoDelSegundoFactor(false, 0),
            despues: new EstadoDelSegundoFactor(true, usuario.CodigosDeRecuperacion.Count));
        if ((await unidadDeTrabajo.GuardarCambiosAsync(ct)).Error is { } error)
        {
            return error;
        }

        // El sello cambió: se renueva la cookie de esta sesión y las demás sesiones de la persona dejan de valer.
        await autenticador.AbrirSesionAsync(usuario, empresaId);
        return new ActivacionConfirmada(codigos);
    }
}

/// <summary>Lo que la bitácora guarda del segundo factor: nunca la clave ni los códigos.</summary>
internal sealed record EstadoDelSegundoFactor(bool Activo, int CodigosDeRecuperacionRestantes);
