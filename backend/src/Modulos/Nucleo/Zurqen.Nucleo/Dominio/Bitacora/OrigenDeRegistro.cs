namespace Zurqen.Nucleo.Dominio.Bitacora;

/// <summary>Desde dónde se hizo la acción registrada en la bitácora.</summary>
public enum OrigenDeRegistro
{
    /// <summary>Una persona desde la aplicación web (la API).</summary>
    Web,

    /// <summary>Un comando de consola del Worker, ejecutado en el servidor (sin persona ni IP).</summary>
    Consola,

    /// <summary>Una tarea que el Worker repite sola, como timbrar lo pendiente (sin persona ni IP).</summary>
    Tarea,
}
