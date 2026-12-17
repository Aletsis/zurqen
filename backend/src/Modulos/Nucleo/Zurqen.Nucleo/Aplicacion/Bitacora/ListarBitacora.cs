using System.Text.Json;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Bitacora;

namespace Zurqen.Nucleo.Aplicacion.Bitacora;

/// <summary>
/// RF-NUC-05: consulta de la bitácora, del más reciente al más antiguo, con filtro por persona (lo que hizo y lo que
/// se hizo sobre ella), acción y fechas (<paramref name="Desde"/> se incluye, <paramref name="Hasta"/> no). La pantalla es Configuración › Bitácora (S1, PR 8).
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

/// <summary>
/// Un registro de la bitácora. <paramref name="Usuario"/> es null cuando lo hizo un comando de consola;
/// <paramref name="PersonaAfectada"/>, cuando la acción no es sobre una persona (entidad <c>usuario</c>).
/// </summary>
public sealed record RegistroDeBitacoraDto(
    Guid Id,
    DateTimeOffset Fecha,
    UsuarioDeBitacoraDto? Usuario,
    UsuarioDeBitacoraDto? PersonaAfectada,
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
            r.Entidad == AccionesDelNucleo.EntidadUsuario && r.EntidadId is { } afectada
                ? new UsuarioDeBitacoraDto(
                    afectada, leido.NombreDeLaPersonaAfectada, leido.CorreoDeLaPersonaAfectada)
                : null,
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

/// <summary>El permiso <c>VerBitacora</c> lo exige el endpoint (RF-NUC-03); RLS limita a la empresa activa.</summary>
public sealed class ListarBitacoraManejador(IBitacoraRepositorio bitacora)
    : IManejador<ListarBitacora, Pagina<RegistroDeBitacoraDto>>
{
    public async Task<Resultado<Pagina<RegistroDeBitacoraDto>>> ManejarAsync(
        ListarBitacora consulta, CancellationToken ct)
    {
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
    public const string RangoDeFechas = "La fecha final debe ser posterior a la inicial.";
}
