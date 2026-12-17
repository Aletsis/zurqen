using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Aplicacion.Funciones;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Usuarios;

/// <summary>Una función asignada a la persona, con el nombre que le da la empresa.</summary>
public sealed record FuncionAsignadaDto(Guid Id, string Nombre);

/// <summary>
/// Una persona de la empresa activa en Configuración › Usuarios (RF-NUC-03, RF-NUC-11). <paramref name="Activo"/>:
/// puede entrar a esta empresa. <paramref name="NombreCompleto"/>: nombre y apellidos, como se muestra.
/// <paramref name="NumeroDeEmpleado"/>: el de esta empresa, null si no lo tiene.
/// </summary>
public sealed record UsuarioDeEmpresaDto(
    Guid Id,
    string Nombre,
    string ApellidoPaterno,
    string? ApellidoMaterno,
    string NombreCompleto,
    string? NumeroDeEmpleado,
    string Correo,
    bool Activo,
    IReadOnlyList<FuncionAsignadaDto> Funciones,
    bool SegundoFactorActivo,
    bool DebeCambiarContrasena)
{
    /// <param name="funciones">Las de la empresa, en <see cref="Funcion.EnOrden"/>: se muestran en ese orden.</param>
    public static UsuarioDeEmpresaDto Desde(PersonaDeLaEmpresa persona, IReadOnlyList<Funcion> funciones)
    {
        var u = persona.Usuario;
        return new(
            u.Id,
            u.Nombre,
            u.ApellidoPaterno,
            u.ApellidoMaterno,
            u.NombreCompleto,
            persona.Membresia.NumeroDeEmpleado?.Valor,
            u.Correo.Valor,
            u.Activo && persona.Membresia.Activa,
            Asignadas(persona.Membresia, funciones),
            u.SegundoFactorActivo,
            u.DebeCambiarContrasena);
    }

    internal static IReadOnlyList<FuncionAsignadaDto> Asignadas(Membresia membresia, IReadOnlyList<Funcion> funciones) =>
        funciones.Where(f => membresia.Tiene(f.Id)).Select(f => new FuncionAsignadaDto(f.Id, f.Nombre)).ToList();
}

/// <summary>Cómo queda la persona, para el antes y el después de la bitácora (RF-NUC-05). Sin secretos.</summary>
public sealed record PersonaEnBitacora(
    Guid Id,
    string Nombre,
    string ApellidoPaterno,
    string? ApellidoMaterno,
    string? NumeroDeEmpleado,
    string Correo,
    bool Activo,
    IReadOnlyList<FuncionAsignadaDto> Funciones)
{
    public static PersonaEnBitacora Desde(UsuarioDeEmpresaDto dto) =>
        new(
            dto.Id,
            dto.Nombre,
            dto.ApellidoPaterno,
            dto.ApellidoMaterno,
            dto.NumeroDeEmpleado,
            dto.Correo,
            dto.Activo,
            dto.Funciones);
}

/// <summary>
/// Lo que comparten los casos de uso de Configuración › Usuarios: quién hace el cambio, las funciones de la empresa,
/// la persona y la situación de Dirección leída con la función bloqueada (S1, PR 7).
/// </summary>
public sealed class PersonasDeLaEmpresa(
    IUsuarioActual usuarioActual,
    IEmpresaActual empresaActual,
    IUsuariosRepositorio usuarios,
    IMembresiasRepositorio membresias,
    IFuncionesRepositorio funciones,
    IEmpresasRepositorio empresas)
{
    /// <summary>La persona con sesión que hace el cambio; los endpoints exigen sesión.</summary>
    public Guid QuienId =>
        usuarioActual.UsuarioId ?? throw new InvalidOperationException("Administrar personas exige una sesión.");

    public Guid EmpresaId =>
        empresaActual.EmpresaId ?? throw new InvalidOperationException("Administrar personas exige una empresa activa.");

    public Task<IReadOnlyList<Funcion>> FuncionesAsync(CancellationToken ct) => funciones.ListarAsync(ct);

    /// <summary>Si la empresa activa exige el número de empleado al dar de alta y al editar (RF-NUC-11).</summary>
    public async Task<bool> ExigeNumeroDeEmpleadoAsync(CancellationToken ct) =>
        (await empresas.ObtenerAsync(EmpresaId, ct)
            ?? throw new InvalidOperationException("La empresa activa no existe.")).NumeroDeEmpleadoObligatorio;

    /// <summary>
    /// Si otra persona de la empresa activa, activa o desactivada, ya tiene ese número (RF-NUC-11).
    /// <paramref name="exceptoUsuarioId"/>: la persona que se edita.
    /// </summary>
    public Task<bool> ExisteNumeroDeEmpleadoAsync(NumeroDeEmpleado numero, Guid? exceptoUsuarioId, CancellationToken ct) =>
        membresias.ExisteNumeroDeEmpleadoAsync(EmpresaId, numero, exceptoUsuarioId, ct);

    /// <summary>
    /// Bloquea Dirección hasta guardar. Se llama antes de leer a la persona, para leerla ya con el bloqueo: dos cambios
    /// simultáneos se revisan uno después del otro.
    /// </summary>
    public async Task<SituacionDeDireccion> BloquearDireccionAsync(
        IReadOnlyList<Funcion> deLaEmpresa, CancellationToken ct)
    {
        var direccion = deLaEmpresa.SingleOrDefault(f => f.EsDireccion)
            ?? throw new InvalidOperationException("La empresa activa no tiene la función de sistema Dirección.");
        return new SituacionDeDireccion(direccion.Id, await membresias.BloquearDireccionAsync(direccion.Id, ct));
    }

    /// <summary>La persona con membresía en la empresa activa, activa o no; null si no la tiene.</summary>
    public async Task<PersonaDeLaEmpresa?> ObtenerAsync(Guid usuarioId, CancellationToken ct)
    {
        if (await membresias.ObtenerAsync(EmpresaId, usuarioId, ct) is not { } membresia)
        {
            return null;
        }

        return await usuarios.ObtenerAsync(usuarioId, ct) is { } usuario ? new PersonaDeLaEmpresa(usuario, membresia) : null;
    }

    /// <summary>Las funciones pedidas, sin repetir; todas deben ser de la empresa activa (400 si no).</summary>
    public static Resultado<IReadOnlyList<Guid>> ValidarFunciones(
        IReadOnlyList<Guid>? pedidas, IReadOnlyList<Funcion> deLaEmpresa)
    {
        if (pedidas is not { Count: > 0 })
        {
            return ErrorDeValidacion.EnCampo("funciones", MensajesDeFunciones.SinFunciones);
        }

        var ids = deLaEmpresa.Select(f => f.Id).ToHashSet();
        if (!pedidas.All(ids.Contains))
        {
            return ErrorDeValidacion.EnCampo("funciones", MensajesDeFunciones.FuncionNoExiste);
        }

        // La conversión implícita de Resultado<T> no aplica cuando T es una interfaz.
        return Resultado<IReadOnlyList<Guid>>.Exito(pedidas.Distinct().ToList());
    }
}
