namespace Zurqen.Facturacion.Dominio.Facturas;

/// <summary>Se guarda y viaja por nombre: no se renombra. Los que siguen llegan con el PAC (RF-FAC-03).</summary>
public enum EstadoDeFactura
{
    /// <summary>Sin folio y sin validez fiscal: se puede editar y eliminar.</summary>
    Borrador,

    /// <summary>Con folio y con su XML sellado y guardado: espera al PAC, y ya no se edita ni se elimina.</summary>
    PorTimbrar,
}
