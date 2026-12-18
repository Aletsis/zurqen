using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Aplicacion.Permisos;
using Zurqen.Nucleo.Contratos.Modulos;

namespace Zurqen.Nucleo.Aplicacion.Sesion;

/// <summary>La sesión de la petición: quién es, en qué empresa y con qué funciones.</summary>
public sealed record ObtenerSesion;

/// <summary><paramref name="Nombre"/>: nombre y apellidos, como se muestra (RF-NUC-11).</summary>
public sealed record UsuarioDeSesionDto(Guid Id, string Correo, string Nombre);

/// <summary>
/// <paramref name="NumeroDeEmpleadoObligatorio"/>: ajuste de la empresa (RF-NUC-11) que Usuarios usa para exigir el
/// número y marcar a quien no lo tiene.
/// </summary>
public sealed record EmpresaDeSesionDto(Guid Id, string Rfc, string RazonSocial, bool NumeroDeEmpleadoObligatorio);

/// <summary>Una función de la persona en la empresa activa; cada empresa define las suyas (RF-NUC-03).</summary>
public sealed record FuncionDeSesionDto(Guid Id, string Nombre);

/// <summary>
/// Se lee en cada petición (no viaja en la cookie), así que un cambio de funciones o de permisos aplica en el
/// siguiente clic. <paramref name="Permisos"/> (RF-NUC-03) son los de la matriz efectiva, en el orden del
/// catálogo: la aplicación web los usa para ocultar lo que la persona no puede usar. <paramref name="Modulos"/>
/// (RF-NUC-13): claves de los módulos activos en la empresa, incluidos los base; la aplicación solo monta esos.
/// </summary>
public sealed record SesionDto(
    UsuarioDeSesionDto Usuario,
    EmpresaDeSesionDto Empresa,
    IReadOnlyList<FuncionDeSesionDto> Funciones,
    IReadOnlyList<Permiso> Permisos,
    IReadOnlyList<string> Modulos,
    bool DebeCambiarContrasena,
    SegundoFactorDeSesionDto SegundoFactor);

/// <summary>
/// RF-NUC-02. <paramref name="DebeActivar"/>: su función lo exige y no lo tiene, así que solo puede activarlo.
/// </summary>
public sealed record SegundoFactorDeSesionDto(
    bool Activo,
    bool Obligatorio,
    bool DebeActivar,
    int CodigosDeRecuperacionRestantes);

public sealed class ObtenerSesionManejador(
    IUsuarioActual usuarioActual,
    IEmpresaActual empresaActual,
    IAccesoActual accesoActual,
    IEmpresasRepositorio empresas,
    IAutenticador autenticador,
    IModulosActivos modulosActivos)
    : IManejador<ObtenerSesion, SesionDto>
{
    public async Task<Resultado<SesionDto>> ManejarAsync(ObtenerSesion consulta, CancellationToken ct)
    {
        if (usuarioActual.UsuarioId is null || empresaActual.EmpresaId is not { } empresaId)
        {
            return new ErrorDeAutenticacion(MensajesDeSesion.SesionNoValida);
        }

        var acceso = await accesoActual.ObtenerAsync(ct);
        var empresa = await empresas.ObtenerAsync(empresaId, ct);

        // Desactivada después de entrar: la cookie sigue siendo auténtica, pero ya no da acceso.
        if (acceso is not { Vigente: true } || empresa is null)
        {
            await autenticador.CerrarSesionAsync();
            return new ErrorDeAutenticacion(MensajesDeSesion.SesionNoValida);
        }

        var usuario = acceso.Usuario;
        return new SesionDto(
            new UsuarioDeSesionDto(usuario.Id, usuario.Correo.Valor, usuario.NombreCompleto),
            new EmpresaDeSesionDto(empresa.Id, empresa.Rfc.Valor, empresa.RazonSocial, empresa.NumeroDeEmpleadoObligatorio),
            acceso.Funciones.Select(f => new FuncionDeSesionDto(f.Id, f.Nombre)).ToList(),
            acceso.Permisos,
            await modulosActivos.ObtenerAsync(ct),
            usuario.DebeCambiarContrasena,
            new SegundoFactorDeSesionDto(
                usuario.SegundoFactorActivo,
                acceso.SegundoFactorObligatorio,
                acceso.DebeActivarSegundoFactor,
                usuario.CodigosDeRecuperacion.Count));
    }
}
