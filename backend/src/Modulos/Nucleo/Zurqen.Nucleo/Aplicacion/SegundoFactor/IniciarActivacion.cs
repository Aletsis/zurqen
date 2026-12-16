using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;

namespace Zurqen.Nucleo.Aplicacion.SegundoFactor;

/// <summary>RF-NUC-02: genera la clave del segundo factor; la URI se entrega una sola vez.</summary>
public sealed record IniciarActivacion;

/// <summary>
/// <paramref name="Uri"/> se dibuja como QR; <paramref name="Clave"/> es la misma clave para escribirla a mano si la
/// app no puede leer el QR. Volver a iniciar la activación genera otra y la anterior deja de servir.
/// </summary>
public sealed record ActivacionIniciada(string Uri, string Clave);

public sealed class IniciarActivacionManejador(
    IUsuarioActual usuarioActual,
    IUsuariosRepositorio usuarios,
    IAutenticadorTotp totp,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<IniciarActivacion, ActivacionIniciada>
{
    public async Task<Resultado<ActivacionIniciada>> ManejarAsync(IniciarActivacion comando, CancellationToken ct)
    {
        if (usuarioActual.UsuarioId is not { } usuarioId
            || await usuarios.ObtenerAsync(usuarioId, ct) is not { Activo: true } usuario)
        {
            return new ErrorDeAutenticacion(MensajesDeSesion.SesionNoValida);
        }

        var clave = totp.NuevaClave();
        if (usuario.PrepararSegundoFactor(clave.Cifrada).Error is { } yaActivo)
        {
            return yaActivo;
        }

        // Sin antes ni después: lo único que cambia es la clave, que nunca va en la bitácora.
        bitacora.Registrar(
            AccionesDelNucleo.ActivacionDelSegundoFactorIniciada, AccionesDelNucleo.EntidadUsuario, usuario.Id);

        if ((await unidadDeTrabajo.GuardarCambiosAsync(ct)).Error is { } error)
        {
            return error;
        }

        return new ActivacionIniciada(CodigoDeAutenticador.Uri(usuario.Correo.Valor, clave.ParaLaApp), clave.ParaLaApp);
    }
}
