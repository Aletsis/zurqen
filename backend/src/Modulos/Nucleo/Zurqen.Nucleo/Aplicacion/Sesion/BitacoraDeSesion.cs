using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Sesion;

/// <summary>Con qué terminó de entrar la persona.</summary>
public enum MetodoDeInicio
{
    /// <summary>Solo contraseña: su función no exige segundo factor y no lo activó.</summary>
    Contrasena,

    /// <summary>Contraseña y código de la app de autenticación.</summary>
    Autenticador,

    /// <summary>Contraseña y uno de sus códigos de recuperación.</summary>
    CodigoDeRecuperacion,
}

/// <summary>Por qué se bloqueó la cuenta (RNF-SEG-04).</summary>
public enum MotivoDeBloqueo
{
    Contrasena,

    CodigoDelSegundoFactor,
}

/// <summary>
/// Registra en la bitácora el inicio de sesión y el bloqueo (RF-NUC-05). Al entrar todavía no hay empresa activa:
/// se activa la empresa a la que entra la persona, porque la bitácora es por empresa y RLS exige que sea la activa.
/// </summary>
public sealed class BitacoraDeSesion(
    IBitacora bitacora,
    IActivacionDeEmpresa activacion,
    IMembresiasRepositorio membresias,
    IUnidadDeTrabajo unidadDeTrabajo)
{
    /// <summary>Agrega el registro del inicio; se guarda con la unidad de trabajo, antes de emitir la cookie.</summary>
    public void RegistrarInicio(Usuario usuario, Guid empresaId, MetodoDeInicio metodo)
    {
        activacion.Activar(empresaId);
        bitacora.Registrar(
            AccionesDelNucleo.SesionIniciada,
            AccionesDelNucleo.EntidadUsuario,
            usuario.Id,
            despues: new InicioRegistrado(
                metodo,
                metodo == MetodoDeInicio.CodigoDeRecuperacion ? usuario.CodigosDeRecuperacion.Count : null));
    }

    /// <summary>
    /// Registra y guarda el bloqueo. Identity ya guardó el bloqueo en sí, así que este registro va en su propia
    /// transacción. Sin <paramref name="empresaId"/> (bloqueo por contraseña), va a la empresa a la que la persona
    /// habría entrado; sin membresía activa no hay empresa donde registrarlo y queda solo en el registro estructurado.
    /// </summary>
    public async Task<Resultado> RegistrarBloqueoAsync(
        Usuario usuario, Guid? empresaId, DateTimeOffset hasta, MotivoDeBloqueo motivo, CancellationToken ct)
    {
        if (empresaId is null)
        {
            var activas = await membresias.ListarActivasAsync(usuario.Id, ct);
            if (activas.Count == 0)
            {
                return Resultado.Exito();
            }

            empresaId = activas[0].EmpresaId;
        }

        activacion.Activar(empresaId.Value);
        bitacora.Registrar(
            AccionesDelNucleo.CuentaBloqueada,
            AccionesDelNucleo.EntidadUsuario,
            usuario.Id,
            despues: new BloqueoRegistrado(motivo, hasta));
        return await unidadDeTrabajo.GuardarCambiosAsync(ct);
    }

    private sealed record InicioRegistrado(MetodoDeInicio Metodo, int? CodigosDeRecuperacionRestantes);

    private sealed record BloqueoRegistrado(MotivoDeBloqueo Motivo, DateTimeOffset BloqueadaHasta);
}
