using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Contratos.Permisos;

namespace Zurqen.Nucleo.Endpoints;

/// <summary>Cuerpo de <c>PUT /usuarios/{id}/funciones</c>.</summary>
public sealed record FuncionesDeUsuario(IReadOnlyList<Guid>? Funciones);

/// <summary>RF-NUC-03: las personas de la empresa activa (Configuración › Usuarios).</summary>
internal static class UsuariosEndpoints
{
    private const string ReglasDeDireccion =
        " Solo alguien de Dirección da, quita o cambia a una persona de Dirección, y nadie se quita Dirección ni se "
        + "desactiva a sí mismo (422).";

    public static void MapearUsuarios(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/usuarios").WithTags("Usuarios").RequerirPermiso(Permiso.AdministrarUsuarios);

        g.MapGet("/", async (
                string? cursor,
                int? limite,
                IManejador<ListarUsuarios, Pagina<UsuarioDeEmpresaDto>> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new ListarUsuarios(cursor, limite), ct)).AHttp(TypedResults.Ok))
            .WithName("ListarUsuarios")
            .WithSummary("Personas de la empresa activa, activas o no, en orden de alta.")
            .Produces<Pagina<UsuarioDeEmpresaDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        g.MapGet("/funciones", async (
                IManejador<ListarFuncionesAsignables, IReadOnlyList<FuncionAsignableDto>> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new ListarFuncionesAsignables(), ct)).AHttp(TypedResults.Ok))
            .WithName("ListarFuncionesAsignables")
            .WithSummary("Funciones de la empresa activa que se pueden asignar a una persona.")
            .Produces<IReadOnlyList<FuncionAsignableDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        g.MapGet("/{id:guid}", async (
                Guid id,
                IManejador<ObtenerUsuario, UsuarioDeEmpresaDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new ObtenerUsuario(id), ct)).AHttp(TypedResults.Ok))
            .WithName("ObtenerUsuario")
            .Produces<UsuarioDeEmpresaDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapPost("/", async (
                CrearUsuario comando,
                IManejador<CrearUsuario, UsuarioCreadoDto> manejador,
                HttpContext http,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(comando, ct)).AHttp(creado =>
                TypedResults.Created($"{http.Request.Path.Value!.TrimEnd('/')}/{creado.Usuario.Id}", creado)))
            .WithName("CrearUsuario")
            .WithSummary("Da de alta a una persona en la empresa activa con una contraseña temporal.")
            .WithDescription(
                "La contraseña temporal solo se regresa en esta respuesta; al entrar, la persona debe cambiarla. Las "
                + "funciones se indican por id y deben ser de la empresa (400 si no). Un correo que ya existe responde "
                + "409." + ReglasDeDireccion + " Queda en la bitácora.")
            .Produces<UsuarioCreadoDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        g.MapPut("/{id:guid}/funciones", async (
                Guid id,
                FuncionesDeUsuario cuerpo,
                IManejador<CambiarFuncionesDeUsuario, UsuarioDeEmpresaDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new CambiarFuncionesDeUsuario(id, cuerpo.Funciones), ct))
                .AHttp(TypedResults.Ok))
            .WithName("CambiarFuncionesDeUsuario")
            .WithSummary("Deja a la persona con exactamente estas funciones.")
            .WithDescription(
                "Aplica en la siguiente petición de la persona, sin cerrar su sesión." + ReglasDeDireccion
                + " Queda en la bitácora con antes y después.")
            .Produces<UsuarioDeEmpresaDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        g.MapPost("/{id:guid}/desactivar", async (
                Guid id,
                IManejador<DesactivarUsuario, UsuarioDeEmpresaDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new DesactivarUsuario(id), ct)).AHttp(TypedResults.Ok))
            .WithName("DesactivarUsuario")
            .WithSummary("Quita a la persona el acceso a la empresa activa y cierra sus sesiones.")
            .WithDescription(
                "Conserva sus otras empresas. Desactivar a alguien ya desactivado no cambia nada." + ReglasDeDireccion
                + " Queda en la bitácora con antes y después.")
            .Produces<UsuarioDeEmpresaDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        g.MapPost("/{id:guid}/restablecer-contrasena", async (
                Guid id,
                IManejador<RestablecerContrasenaDeUsuario, ContrasenaTemporalDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new RestablecerContrasenaDeUsuario(id), ct)).AHttp(TypedResults.Ok))
            .WithName("RestablecerContrasenaDeUsuario")
            .WithSummary("Genera una contraseña temporal para la persona, la desbloquea y cierra sus sesiones.")
            .WithDescription(
                "La contraseña temporal solo se regresa en esta respuesta. Responde 422 si la persona está "
                + "desactivada, si es quien la pide, si es de Dirección y quien la pide no, o si también pertenece a "
                + "otra empresa (se restablece desde la consola). Queda en la bitácora sin la contraseña.")
            .Produces<ContrasenaTemporalDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        g.MapPost("/{id:guid}/restablecer-segundo-factor", async (
                Guid id,
                IManejador<RestablecerSegundoFactorDeUsuario, UsuarioDeEmpresaDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new RestablecerSegundoFactorDeUsuario(id), ct)).AHttp(TypedResults.Ok))
            .WithName("RestablecerSegundoFactorDeUsuario")
            .WithSummary("Quita el segundo factor de la persona y cierra sus sesiones.")
            .WithDescription(
                "Para quien perdió el teléfono y sus códigos de recuperación. Si su función lo exige, al entrar tendrá "
                + "que activarlo de nuevo. Sin segundo factor activo no cambia nada. Responde 422 si la persona está "
                + "desactivada, si es quien lo pide, si es de Dirección y quien lo pide no, o si también pertenece a "
                + "otra empresa (se restablece desde la consola). Queda en la bitácora.")
            .Produces<UsuarioDeEmpresaDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }
}
