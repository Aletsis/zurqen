using System.Text.Json;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Funciones;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Funciones;

namespace Zurqen.Nucleo.Aplicacion.Bitacora;

/// <summary>
/// RF-NUC-05: consulta de la bitácora, del más reciente al más antiguo, con filtro por persona, acción y fechas
/// (<paramref name="Desde"/> se incluye, <paramref name="Hasta"/> no). La pantalla llega en el S2.
/// </summary>
public sealed record ListarBitacora(
    Guid? UsuarioId = null,
    string? Accion = null,
    DateTimeOffset? Desde = null,
    DateTimeOffset? Hasta = null,
    string? Cursor = null,
    int? Limite = null);

/// <summary>Quien hizo la acción. <paramref name="Nombre"/> y <paramref name="Correo"/> son null si ya no es visible.</summary>
public sealed record UsuarioDeBitacoraDto(Guid Id, string? Nombre, string? Correo);

/// <summary>Un registro de la bitácora. <paramref name="Usuario"/> es null cuando lo hizo un comando de consola.</summary>
public sealed record RegistroDeBitacoraDto(
    Guid Id,
    DateTimeOffset Fecha,
    UsuarioDeBitacoraDto? Usuario,
    OrigenDeRegistro Origen,
    string Accion,
    string Entidad,
    Guid? EntidadId,
    JsonElement? Antes,
    JsonElement? Despues,
    string? Ip)
{
    public static RegistroDeBitacoraDto Desde(RegistroConUsuario leido)
    {
        var r = leido.Registro;
        return new RegistroDeBitacoraDto(
            r.Id,
            r.CreadoEn,
            r.UsuarioId is { } id ? new UsuarioDeBitacoraDto(id, leido.Nombre, leido.Correo) : null,
            r.Origen,
            r.Accion,
            r.Entidad,
            r.EntidadId,
            Json(r.Antes),
            Json(r.Despues),
            r.Ip?.ToString());
    }

    private static JsonElement? Json(string? texto) =>
        texto is null ? null : JsonDocument.Parse(texto).RootElement.Clone();
}

public sealed class ListarBitacoraManejador(
    IUsuarioActual usuarioActual,
    IEmpresaActual empresaActual,
    IMembresiasRepositorio membresias,
    IFuncionesRepositorio funciones,
    IBitacoraRepositorio bitacora)
    : IManejador<ListarBitacora, Pagina<RegistroDeBitacoraDto>>
{
    /// <summary>
    /// Mientras llega el permiso <c>VerBitacora</c> (RF-NUC-03, PR 6), las funciones que lo tienen en la matriz
    /// predeterminada.
    /// </summary>
    private static readonly Plantilla[] FuncionesQueLaVen = [Plantilla.Direccion, Plantilla.Administracion];

    public async Task<Resultado<Pagina<RegistroDeBitacoraDto>>> ManejarAsync(
        ListarBitacora consulta, CancellationToken ct)
    {
        if (usuarioActual.UsuarioId is not { } usuarioId
            || empresaActual.EmpresaId is not { } empresaId
            || await membresias.ObtenerAsync(empresaId, usuarioId, ct) is not { Activa: true } membresia)
        {
            return new ErrorDeAutenticacion(MensajesDeSesion.SesionNoValida);
        }

        if (!(await funciones.DeAsync(membresia, ct)).Any(f => f.Plantilla is { } p && FuncionesQueLaVen.Contains(p)))
        {
            return new ErrorDeAcceso(MensajesDeBitacora.SinPermiso);
        }

        var solicitud = SolicitudDePagina.Crear(consulta.Cursor, consulta.Limite);
        if (solicitud.Error is { } error)
        {
            return error;
        }

        if (consulta.Desde is { } desde && consulta.Hasta is { } hasta && desde >= hasta)
        {
            return ErrorDeValidacion.EnCampo("hasta", MensajesDeBitacora.RangoDeFechas);
        }

        var accion = string.IsNullOrWhiteSpace(consulta.Accion) ? null : consulta.Accion.Trim();
        var leidos = await bitacora.ListarAsync(
            new FiltroDeBitacora(consulta.UsuarioId, accion, consulta.Desde, consulta.Hasta), solicitud.Valor, ct);
        return Pagina.Crear(leidos, solicitud.Valor, l => l.Registro.Id, RegistroDeBitacoraDto.Desde);
    }
}

/// <summary>Mensajes de la bitácora que ve la persona; las pruebas los verifican tal cual.</summary>
public static class MensajesDeBitacora
{
    public const string SinPermiso = "Tu función no permite ver la bitácora.";

    public const string RangoDeFechas = "La fecha final debe ser posterior a la inicial.";
}
