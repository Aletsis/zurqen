using Microsoft.AspNetCore.Http;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Infraestructura.Datos;
using Zurqen.Nucleo.Infraestructura.Tareas;

namespace Zurqen.Nucleo.Infraestructura.Bitacora;

/// <summary>
/// Agrega el registro al contexto del Núcleo: se guarda con <c>IUnidadDeTrabajo</c> en la misma transacción que el
/// cambio (S1, D7). Con petición HTTP, la persona es el usuario actual y la IP la de la conexión (ya corregida por
/// <c>ForwardedHeaders</c> con los proxies de confianza); sin petición, es una tarea o un comando de consola del
/// Worker.
/// </summary>
public sealed class BitacoraEf(
    NucleoDbContext db,
    IUsuarioActual usuarioActual,
    IEmpresaActual empresaActual,
    IHttpContextAccessor http,
    TareaActual tarea) : IBitacora
{
    public void Registrar(string accion, string entidad, Guid? entidadId, object? antes = null, object? despues = null)
    {
        var empresaId = empresaActual.EmpresaId
            ?? throw new InvalidOperationException("No hay empresa activa para registrar en la bitácora.");
        var peticion = http.HttpContext;
        var registro = RegistroDeBitacora.Crear(
            peticion is null ? null : usuarioActual.UsuarioId,
            peticion is not null ? OrigenDeRegistro.Web
                : tarea.EnCurso ? OrigenDeRegistro.Tarea : OrigenDeRegistro.Consola,
            accion,
            entidad,
            entidadId,
            SerializadorDeBitacora.Serializar(antes),
            SerializadorDeBitacora.Serializar(despues),
            peticion?.Connection.RemoteIpAddress);
        if (registro.Error is { } error)
        {
            // Una acción o entidad vacía es un error de programación, no un dato que capture una persona.
            throw new ArgumentException($"Registro de bitácora inválido: {error.Mensaje}");
        }

        registro.Valor.AsignarEmpresa(empresaId);
        db.Bitacora.Add(registro.Valor);
    }
}
