namespace Zurqen.Facturacion.Dominio.Facturas;

/// <summary>Se guarda y viaja por nombre: no se renombra.</summary>
public enum EstadoDeFactura
{
    /// <summary>Sin folio y sin validez fiscal: se puede editar y eliminar.</summary>
    Borrador,

    /// <summary>Con folio y con su XML sellado y guardado: espera al PAC, y no se cambia porque ya podría estar timbrada.</summary>
    PorTimbrar,

    /// <summary>Con UUID: es un documento legal y ya no cambia nunca (RF-FAC-05).</summary>
    Timbrada,

    /// <summary>El PAC dijo qué está mal y no la timbró: se corrige o se descarta, y conserva su folio.</summary>
    Rechazada,

    /// <summary>
    /// Pasaron las 72 horas que da el SAT. Si el PAC confirma que no la timbró, se puede emitir otra vez con el mismo folio.
    /// </summary>
    Vencida,

    /// <summary>Alguien decidió no timbrarla. Conserva su folio.</summary>
    Descartada,
}
