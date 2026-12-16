using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Usuarios;

/// <summary>
/// Alta de una persona en la empresa activa con una contraseña temporal (RF-NUC-03). <paramref name="Funciones"/>: ids
/// de funciones de la empresa; Dirección solo la da alguien de Dirección.
/// </summary>
public sealed record CrearUsuario(string? Correo, string? Nombre, IReadOnlyList<Guid>? Funciones);

/// <summary>La contraseña temporal se muestra una sola vez: ZURQEN solo guarda su cifrado.</summary>
public sealed record UsuarioCreadoDto(UsuarioDeEmpresaDto Usuario, string ContrasenaTemporal);

/// <summary>
/// Un correo que ya existe responde 409 sin decir en qué empresa está: por ahora cada persona pertenece a una sola
/// empresa (S1, PR 7). Queda en la bitácora (RF-NUC-05) sin la contraseña.
/// </summary>
public sealed class CrearUsuarioManejador(
    PersonasDeLaEmpresa personas,
    IUsuariosRepositorio usuarios,
    IMembresiasRepositorio membresias,
    IContrasenas contrasenas,
    IGeneradorDeContrasenas generador,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<CrearUsuario, UsuarioCreadoDto>
{
    public async Task<Resultado<UsuarioCreadoDto>> ManejarAsync(CrearUsuario comando, CancellationToken ct)
    {
        var funciones = await personas.FuncionesAsync(ct);
        var usuario = Usuario.Crear(comando.Correo, comando.Nombre);
        var pedidas = PersonasDeLaEmpresa.ValidarFunciones(comando.Funciones, funciones);
        if (Unir(usuario.Error, pedidas.Error) is { } invalido)
        {
            return invalido;
        }

        var direccion = await personas.BloquearDireccionAsync(funciones, ct);
        var regla = ReglasDeDireccion.PuedeDarDeAlta(direccion, personas.QuienId, pedidas.Valor);
        if (regla.Error is { } rechazo)
        {
            return rechazo;
        }

        if (await usuarios.ExisteCorreoAsync(usuario.Valor.Correo, ct))
        {
            return new ErrorDeConflicto(MensajesDeUsuarios.CorreoRegistrado);
        }

        var contrasenaTemporal = generador.Generar();
        usuario.Valor.AsignarContrasenaTemporal(contrasenas.Cifrar(usuario.Valor, contrasenaTemporal));
        var membresia = Membresia.Crear(usuario.Valor.Id, pedidas.Valor).Valor;
        usuarios.Agregar(usuario.Valor);
        membresias.Agregar(membresia);

        var creado = UsuarioDeEmpresaDto.Desde(new PersonaDeLaEmpresa(usuario.Valor, membresia), funciones);
        bitacora.Registrar(
            AccionesDelNucleo.UsuarioCreado,
            AccionesDelNucleo.EntidadUsuario,
            creado.Id,
            null,
            PersonaEnBitacora.Desde(creado));

        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error switch
        {
            null => new UsuarioCreadoDto(creado, contrasenaTemporal),
            ErrorDeConflicto => new ErrorDeConflicto(MensajesDeUsuarios.CorreoRegistrado),
            var otro => otro,
        };
    }

    /// <summary>Junta los errores de la persona y de las funciones para mostrarlos todos a la vez.</summary>
    private static ErrorDeValidacion? Unir(Error? deUsuario, Error? deFunciones)
    {
        var errores = new[] { deUsuario, deFunciones }
            .OfType<ErrorDeValidacion>()
            .SelectMany(e => e.Errores)
            .ToDictionary();
        return errores.Count > 0 ? new ErrorDeValidacion(errores) : null;
    }
}
