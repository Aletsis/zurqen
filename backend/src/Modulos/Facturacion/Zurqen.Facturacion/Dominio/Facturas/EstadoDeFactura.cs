namespace Zurqen.Facturacion.Dominio.Facturas;

/// <summary>Se guarda y viaja por nombre: no se renombra. Los del timbrado llegan con él (RF-FAC-03).</summary>
public enum EstadoDeFactura
{
    /// <summary>Sin folio y sin validez fiscal: se puede editar y eliminar.</summary>
    Borrador,
}
