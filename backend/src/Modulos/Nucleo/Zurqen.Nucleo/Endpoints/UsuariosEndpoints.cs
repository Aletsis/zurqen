using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Contratos.Permisos;

namespace Zurqen.Nucleo.Endpoints;

/// <summary>Cuerpo de <c>PUT /usuarios/{id}</c>: todos los datos editables de la persona.</summary>
public sealed record DatosDeUsuario(
    string? Nombre,
    string? ApellidoPaterno,
    string? ApellidoMaterno,
    string? NumeroDeEmpleado,
    IReadOnlyList<Guid>? Funciones);

/// <summary>
/// RF-NUC-03 y RF-NUC-11: las personas de la empresa activa (Configuración › Usuarios). AdministrarUsuarios da los
/// accesos (alta, contraseña, segundo factor, desactivar) y EditarDatosDePersonas los datos (nombre, número de
/// empleado y funciones); con cualquiera de los dos se lee la lista.
/// </summary>
internal static class UsuariosEndpoints
{
    private const string ReglasDeDireccion =
        " Solo alguien de Dirección da, quita, edita o cambia a una persona de Dirección, y nadie se quita Dirección "
        + "ni se desactiva a sí mismo (422).";

    public static void MapearUsuarios(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/usuarios").WithTags("Usuarios");
        var lectura = g.MapGroup("/")
            .RequerirAlgunPermiso(PermisoDelNucleo.AdministrarUsuarios, PermisoDelNucleo.EditarDatosDePersonas);
        var accesos = g.MapGroup("/").RequerirPermiso(PermisoDelNucleo.AdministrarUsuarios);

        lectura.MapGet("/", async (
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

        lectura.MapGet("/funciones", async (
                IManejador<ListarFuncionesAsignables, IReadOnlyList<FuncionAsignableDto>> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new ListarFuncionesAsignables(), ct)).AHttp(TypedResults.Ok))
            .WithName("ListarFuncionesAsignables")
            .WithSummary("Funciones de la empresa activa que se pueden asignar a una persona.")
            .Produces<IReadOnlyList<FuncionAsignableDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        lectura.MapGet("/{id:guid}", async (
                Guid id,
                IManejador<ObtenerUsuario, UsuarioDeEmpresaDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new ObtenerUsuario(id), ct)).AHttp(TypedResults.Ok))
            .WithName("ObtenerUsuario")
            .Produces<UsuarioDeEmpresaDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        accesos.MapPost("/", async (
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
                + "funciones se indican por id y deben ser de la empresa (400 si no). El número de empleado es "
                + "opcional, salvo que la empresa lo exija (400). Un correo, o un número de empleado que ya tiene otra "
                + "persona de la empresa, responde 409." + ReglasDeDireccion + " Queda en la bitácora.")
            .Produces<UsuarioCreadoDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        g.MapPut("/{id:guid}", async (
                Guid id,
                DatosDeUsuario cuerpo,
                IManejador<EditarUsuario, UsuarioDeEmpresaDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(
                    new EditarUsuario(
                        id,
                        cuerpo.Nombre,
                        cuerpo.ApellidoPaterno,
                        cuerpo.ApellidoMaterno,
                        cuerpo.NumeroDeEmpleado,
                        cuerpo.Funciones),
                    ct))
                .AHttp(TypedResults.Ok))
            .RequerirPermiso(PermisoDelNucleo.EditarDatosDePersonas)
            .WithName("EditarUsuario")
            .WithSummary("Cambia el nombre, los apellidos, el número de empleado y las funciones de la persona.")
            .WithDescription(
                "Se mandan todos los datos: un apellido materno o un número de empleado vacío se borra. El número es "
                + "obligatorio si la empresa lo exige (400) y responde 409 si ya lo tiene otra persona de la empresa, "
                + "aunque esté desactivada. Las funciones aplican en la siguiente petición de la persona, sin cerrar su "
                + "sesión. Responde 422 si la persona está desactivada." + ReglasDeDireccion
                + " Si nada cambia no se registra; si cambia, queda en la bitácora con antes y después.")
            .Produces<UsuarioDeEmpresaDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        accesos.MapPost("/{id:guid}/desactivar", async (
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

        accesos.MapPost("/{id:guid}/restablecer-contrasena", async (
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

        accesos.MapPost("/{id:guid}/restablecer-segundo-factor", async (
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
