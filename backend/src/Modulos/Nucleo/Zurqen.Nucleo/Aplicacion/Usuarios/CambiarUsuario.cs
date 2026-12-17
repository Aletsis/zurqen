using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Usuarios;

/// <summary>
/// Datos de la persona en la empresa activa (RF-NUC-11, RF-NUC-03): nombre, apellidos, número de empleado y
/// exactamente estas funciones. Se mandan todos: un campo vacío borra el apellido materno o el número de empleado.
/// </summary>
public sealed record EditarUsuario(
    Guid UsuarioId,
    string? Nombre,
    string? ApellidoPaterno,
    string? ApellidoMaterno,
    string? NumeroDeEmpleado,
    IReadOnlyList<Guid>? Funciones);

/// <summary>Le quita el acceso a la empresa activa y cierra sus sesiones (RF-NUC-03).</summary>
public sealed record DesactivarUsuario(Guid UsuarioId);

/// <summary>Genera una contraseña temporal para la persona (RF-NUC-03).</summary>
public sealed record RestablecerContrasenaDeUsuario(Guid UsuarioId);

/// <summary>Quita el segundo factor de otra persona y cierra sus sesiones (RF-NUC-02; S1, PR 8).</summary>
public sealed record RestablecerSegundoFactorDeUsuario(Guid UsuarioId);

/// <summary>La contraseña temporal se muestra una sola vez.</summary>
public sealed record ContrasenaTemporalDto(string ContrasenaTemporal);

/// <summary>Estado de la contraseña para la bitácora: nunca lleva la contraseña ni su cifrado.</summary>
public sealed record ContrasenaEnBitacora(bool Temporal, DateTimeOffset? BloqueadaHasta);

/// <summary>
/// Lo pide quien tiene EditarDatosDePersonas (RF-NUC-03). Los permisos se leen en cada petición, así que un cambio de
/// funciones aplica en el siguiente clic sin cerrar sesión. Con las reglas de Dirección: a una persona de Dirección
/// solo la edita alguien de Dirección, aunque solo cambie su nombre, y nadie se quita Dirección. No edita a personas
/// desactivadas. Si la empresa exige el número de empleado, no se guarda sin él. Si nada cambia, no guarda ni
/// registra; si algo cambia, queda en la bitácora con antes y después (RF-NUC-05).
/// </summary>
public sealed class EditarUsuarioManejador(
    PersonasDeLaEmpresa personas,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<EditarUsuario, UsuarioDeEmpresaDto>
{
    public async Task<Resultado<UsuarioDeEmpresaDto>> ManejarAsync(EditarUsuario comando, CancellationToken ct)
    {
        var funciones = await personas.FuncionesAsync(ct);
        var nombre = NombreDePersona.Crear(comando.Nombre, comando.ApellidoPaterno, comando.ApellidoMaterno);
        var pedidas = PersonasDeLaEmpresa.ValidarFunciones(comando.Funciones, funciones);
        var numero = NumeroDeEmpleado.Crear(comando.NumeroDeEmpleado, await personas.ExigeNumeroDeEmpleadoAsync(ct));
        if (ErrorDeValidacion.Unir(nombre.Error, pedidas.Error, numero.Error) is { } invalido)
        {
            return invalido;
        }

        var direccion = await personas.BloquearDireccionAsync(funciones, ct);
        if (await personas.ObtenerAsync(comando.UsuarioId, ct) is not { } persona)
        {
            return new ErrorNoEncontrado(MensajesDeUsuarios.NoExiste);
        }

        if (!persona.Membresia.Activa)
        {
            return new ErrorDeRegla(MensajesDeUsuarios.Desactivada);
        }

        var regla = ReglasDeDireccion.PuedeCambiarFunciones(direccion, personas.QuienId, persona.Membresia, pedidas.Valor);
        if (regla.Error is { } rechazo)
        {
            return rechazo;
        }

        if (numero.Valor is { } numeroPedido
            && numeroPedido != persona.Membresia.NumeroDeEmpleado
            && await personas.ExisteNumeroDeEmpleadoAsync(numeroPedido, persona.Usuario.Id, ct))
        {
            return new ErrorDeConflicto(MensajesDeUsuarios.NumeroDeEmpleadoRepetido);
        }

        var antes = UsuarioDeEmpresaDto.Desde(persona, funciones);
        var cambioElNombre = persona.Usuario.CambiarNombre(nombre.Valor);
        var cambioElNumero = persona.Membresia.CambiarNumeroDeEmpleado(numero.Valor);
        var cambiaronLasFunciones = !persona.Membresia.FuncionIds.SequenceEqual(pedidas.Valor.Order());
        if (!(cambioElNombre || cambioElNumero || cambiaronLasFunciones))
        {
            return antes;
        }

        persona.Membresia.CambiarFunciones(pedidas.Valor);
        var despues = UsuarioDeEmpresaDto.Desde(persona, funciones);
        bitacora.Registrar(
            AccionesDelNucleo.UsuarioEditado,
            AccionesDelNucleo.EntidadUsuario,
            persona.Usuario.Id,
            PersonaEnBitacora.Desde(antes),
            PersonaEnBitacora.Desde(despues));
        return await Guardar.Y(unidadDeTrabajo, despues, ct);
    }
}

/// <summary>
/// Desactiva solo la membresía: la persona conserva sus otras empresas. Renovar su sello cierra sus sesiones abiertas
/// (también las de otras empresas, que vuelven a entrar); mientras tanto, cada petición ya revisa que la membresía siga
/// activa. Desactivar a alguien ya desactivado no cambia nada.
/// </summary>
public sealed class DesactivarUsuarioManejador(
    PersonasDeLaEmpresa personas,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<DesactivarUsuario, UsuarioDeEmpresaDto>
{
    public async Task<Resultado<UsuarioDeEmpresaDto>> ManejarAsync(DesactivarUsuario comando, CancellationToken ct)
    {
        var funciones = await personas.FuncionesAsync(ct);
        var direccion = await personas.BloquearDireccionAsync(funciones, ct);
        if (await personas.ObtenerAsync(comando.UsuarioId, ct) is not { } persona)
        {
            return new ErrorNoEncontrado(MensajesDeUsuarios.NoExiste);
        }

        var antes = UsuarioDeEmpresaDto.Desde(persona, funciones);
        if (!persona.Membresia.Activa)
        {
            return antes;
        }

        var regla = ReglasDeDireccion.PuedeDesactivar(direccion, personas.QuienId, persona.Membresia);
        if (regla.Error is { } rechazo)
        {
            return rechazo;
        }

        persona.Membresia.Desactivar();
        persona.Usuario.RenovarSello();
        var despues = UsuarioDeEmpresaDto.Desde(persona, funciones);
        bitacora.Registrar(
            AccionesDelNucleo.UsuarioDesactivado,
            AccionesDelNucleo.EntidadUsuario,
            persona.Usuario.Id,
            PersonaEnBitacora.Desde(antes),
            PersonaEnBitacora.Desde(despues));
        return await Guardar.Y(unidadDeTrabajo, despues, ct);
    }
}

/// <summary>
/// La contraseña temporal desbloquea la cuenta y cierra sus sesiones; al entrar, la persona solo puede cambiarla.
/// Como la contraseña es una para todas sus empresas, a quien también pertenece a otra empresa solo se le restablece
/// desde la consola del servidor (S1, PR 7).
/// </summary>
public sealed class RestablecerContrasenaDeUsuarioManejador(
    PersonasDeLaEmpresa personas,
    IMembresiasRepositorio membresias,
    IContrasenas contrasenas,
    IGeneradorDeContrasenas generador,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<RestablecerContrasenaDeUsuario, ContrasenaTemporalDto>
{
    public async Task<Resultado<ContrasenaTemporalDto>> ManejarAsync(
        RestablecerContrasenaDeUsuario comando, CancellationToken ct)
    {
        var funciones = await personas.FuncionesAsync(ct);
        var direccion = await personas.BloquearDireccionAsync(funciones, ct);
        if (await personas.ObtenerAsync(comando.UsuarioId, ct) is not { } persona)
        {
            return new ErrorNoEncontrado(MensajesDeUsuarios.NoExiste);
        }

        var regla = ReglasDeDireccion.PuedeRestablecerContrasena(direccion, personas.QuienId, persona.Membresia);
        if (regla.Error is { } rechazo)
        {
            return rechazo;
        }

        if (await membresias.TieneOtrasEmpresasAsync(persona.Usuario.Id, ct))
        {
            return new ErrorDeRegla(MensajesDeUsuarios.DeOtraEmpresa);
        }

        var usuario = persona.Usuario;
        var antes = new ContrasenaEnBitacora(usuario.DebeCambiarContrasena, usuario.BloqueadoHasta);
        var contrasenaTemporal = generador.Generar();
        usuario.AsignarContrasenaTemporal(contrasenas.Cifrar(usuario, contrasenaTemporal));
        bitacora.Registrar(
            AccionesDelNucleo.ContrasenaRestablecida,
            AccionesDelNucleo.EntidadUsuario,
            usuario.Id,
            antes,
            new ContrasenaEnBitacora(Temporal: true, BloqueadaHasta: null));
        return await Guardar.Y(unidadDeTrabajo, new ContrasenaTemporalDto(contrasenaTemporal), ct);
    }
}

/// <summary>
/// Para quien perdió el teléfono y sus códigos de recuperación: el mismo caso de uso que el comando
/// <c>restablecer-segundo-factor</c> (<see cref="QuitarSegundoFactor"/>), con las reglas de la contraseña: nadie se lo
/// restablece a sí mismo, ni a alguien desactivado, y a Dirección solo Dirección. Como el segundo factor es uno para
/// todas las empresas de la persona, a quien también pertenece a otra solo se le restablece desde la consola. Si su
/// función lo exige, al entrar tendrá que activarlo de nuevo. Sin segundo factor activo no cambia nada.
/// </summary>
public sealed class RestablecerSegundoFactorDeUsuarioManejador(
    PersonasDeLaEmpresa personas,
    IMembresiasRepositorio membresias,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<RestablecerSegundoFactorDeUsuario, UsuarioDeEmpresaDto>
{
    public async Task<Resultado<UsuarioDeEmpresaDto>> ManejarAsync(
        RestablecerSegundoFactorDeUsuario comando, CancellationToken ct)
    {
        var funciones = await personas.FuncionesAsync(ct);
        var direccion = await personas.BloquearDireccionAsync(funciones, ct);
        if (await personas.ObtenerAsync(comando.UsuarioId, ct) is not { } persona)
        {
            return new ErrorNoEncontrado(MensajesDeUsuarios.NoExiste);
        }

        var regla = ReglasDeDireccion.PuedeRestablecerSegundoFactor(direccion, personas.QuienId, persona.Membresia);
        if (regla.Error is { } rechazo)
        {
            return rechazo;
        }

        if (!persona.Usuario.SegundoFactorActivo)
        {
            return UsuarioDeEmpresaDto.Desde(persona, funciones);
        }

        if (await membresias.TieneOtrasEmpresasAsync(persona.Usuario.Id, ct))
        {
            return new ErrorDeRegla(MensajesDeUsuarios.SegundoFactorDeOtraEmpresa);
        }

        QuitarSegundoFactor.YRegistrar(persona.Usuario, bitacora);
        return await Guardar.Y(unidadDeTrabajo, UsuarioDeEmpresaDto.Desde(persona, funciones), ct);
    }
}

internal static class Guardar
{
    /// <summary>Guarda y regresa <paramref name="valor"/>; un conflicto al guardar es un cambio simultáneo (409).</summary>
    public static async Task<Resultado<T>> Y<T>(IUnidadDeTrabajo unidadDeTrabajo, T valor, CancellationToken ct)
    {
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error switch
        {
            null => valor,
            ErrorDeConflicto => new ErrorDeConflicto(MensajesDeUsuarios.CambioSimultaneo),
            var otro => otro,
        };
    }
}
