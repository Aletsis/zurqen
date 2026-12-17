using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Usuarios;

/// <summary>
/// Alta de una persona en la empresa activa con una contraseña temporal (RF-NUC-03, RF-NUC-11).
/// <paramref name="Funciones"/>: ids de funciones de la empresa; Dirección solo la da alguien de Dirección.
/// <paramref name="NumeroDeEmpleado"/>: opcional, salvo que la empresa lo exija.
/// </summary>
public sealed record CrearUsuario(
    string? Correo,
    string? Nombre,
    string? ApellidoPaterno,
    string? ApellidoMaterno,
    string? NumeroDeEmpleado,
    IReadOnlyList<Guid>? Funciones);

/// <summary>La contraseña temporal se muestra una sola vez: ZURQEN solo guarda su cifrado.</summary>
public sealed record UsuarioCreadoDto(UsuarioDeEmpresaDto Usuario, string ContrasenaTemporal);

/// <summary>
/// Un correo que ya existe responde 409 sin decir en qué empresa está: por ahora cada persona pertenece a una sola
/// empresa (S1, PR 7). Un número de empleado que ya tiene otra persona de la empresa también responde 409. Queda en la
/// bitácora (RF-NUC-05) sin la contraseña.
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
        var usuario = Usuario.Crear(comando.Correo, comando.Nombre, comando.ApellidoPaterno, comando.ApellidoMaterno);
        var pedidas = PersonasDeLaEmpresa.ValidarFunciones(comando.Funciones, funciones);
        var numero = NumeroDeEmpleado.Crear(comando.NumeroDeEmpleado, await personas.ExigeNumeroDeEmpleadoAsync(ct));
        if (ErrorDeValidacion.Unir(usuario.Error, pedidas.Error, numero.Error) is { } invalido)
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

        if (numero.Valor is { } numeroPedido
            && await personas.ExisteNumeroDeEmpleadoAsync(numeroPedido, null, ct))
        {
            return new ErrorDeConflicto(MensajesDeUsuarios.NumeroDeEmpleadoRepetido);
        }

        var contrasenaTemporal = generador.Generar();
        usuario.Valor.AsignarContrasenaTemporal(contrasenas.Cifrar(usuario.Valor, contrasenaTemporal));
        var membresia = Membresia.Crear(usuario.Valor.Id, pedidas.Valor, numero.Valor).Valor;
        usuarios.Agregar(usuario.Valor);
        membresias.Agregar(membresia);

        var creado = UsuarioDeEmpresaDto.Desde(new PersonaDeLaEmpresa(usuario.Valor, membresia), funciones);
        bitacora.Registrar(
            AccionesDelNucleo.UsuarioCreado,
            AccionesDelNucleo.EntidadUsuario,
            creado.Id,
            null,
            PersonaEnBitacora.Desde(creado));

        // Un conflicto aquí es otra alta simultánea con el mismo correo o número de empleado.
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error switch
        {
            null => new UsuarioCreadoDto(creado, contrasenaTemporal),
            ErrorDeConflicto => new ErrorDeConflicto(MensajesDeUsuarios.AltaSimultanea),
            var otro => otro,
        };
    }
}
