using System.Net;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Bitacora;

/// <summary>
/// Un movimiento en la empresa: quién, qué, sobre qué dato, cómo estaba antes y después, desde dónde y cuándo (RF-NUC-05).
/// Inmutable: sin métodos que la cambien, y la base de datos rechaza actualizarla o borrarla (RNF-CUM-01).
/// </summary>
public sealed class RegistroDeBitacora : EntidadDeEmpresa
{
    public const int LongitudMaxima = 100;

    /// <summary>Para EF Core.</summary>
    private RegistroDeBitacora()
    {
        Accion = null!;
        Entidad = null!;
    }

    private RegistroDeBitacora(
        Guid? usuarioId, OrigenDeRegistro origen, string accion, string entidad, Guid? entidadId,
        string? antes, string? despues, IPAddress? ip)
    {
        UsuarioId = usuarioId;
        Origen = origen;
        Accion = accion;
        Entidad = entidad;
        EntidadId = entidadId;
        Antes = antes;
        Despues = despues;
        Ip = ip;
    }

    /// <summary>Persona que hizo la acción; null si la hizo un comando de consola.</summary>
    public Guid? UsuarioId { get; private set; }

    public OrigenDeRegistro Origen { get; private set; }

    public string Accion { get; private set; }

    public string Entidad { get; private set; }

    public Guid? EntidadId { get; private set; }

    /// <summary>JSON del dato antes de la acción, sin secretos; null si no aplica.</summary>
    public string? Antes { get; private set; }

    /// <summary>JSON del dato después de la acción, sin secretos; null si no aplica.</summary>
    public string? Despues { get; private set; }

    /// <summary>IP de quien hizo la petición (detrás del proxy de confianza); null desde la consola.</summary>
    public IPAddress? Ip { get; private set; }

    public static Resultado<RegistroDeBitacora> Crear(
        Guid? usuarioId, OrigenDeRegistro origen, string? accion, string? entidad, Guid? entidadId,
        string? antes, string? despues, IPAddress? ip)
    {
        var errores = new Dictionary<string, string[]>();
        Validar(errores, "accion", accion);
        Validar(errores, "entidad", entidad);
        if (errores.Count > 0)
        {
            return new ErrorDeValidacion(errores);
        }

        return new RegistroDeBitacora(usuarioId, origen, accion!.Trim(), entidad!.Trim(), entidadId, antes, despues, ip);
    }

    private static void Validar(Dictionary<string, string[]> errores, string campo, string? valor)
    {
        if ((valor?.Trim().Length ?? 0) is 0 or > LongitudMaxima)
        {
            errores[campo] = [$"El campo {campo} es obligatorio y admite hasta {LongitudMaxima} caracteres."];
        }
    }
}
