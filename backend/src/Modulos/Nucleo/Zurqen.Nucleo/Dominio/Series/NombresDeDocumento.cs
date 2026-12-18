using Zurqen.Nucleo.Contratos.Folios;

namespace Zurqen.Nucleo.Dominio.Series;

public static class NombresDeDocumento
{
    /// <summary>Como se lee en los mensajes: "para facturas".</summary>
    public static string EnPlural(this TipoDocumento tipo) => tipo switch
    {
        TipoDocumento.Cotizacion => "cotizaciones",
        TipoDocumento.Factura => "facturas",
        TipoDocumento.NotaCredito => "notas de crédito",
        TipoDocumento.Pago => "pagos",
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, null),
    };
}
