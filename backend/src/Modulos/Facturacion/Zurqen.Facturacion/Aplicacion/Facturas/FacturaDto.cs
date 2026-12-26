using System.Globalization;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Fiscal.Contratos.Impuestos;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>Una factura en el listado.</summary>
/// <param name="Folio">Con el prefijo de su serie, "F12"; null si es borrador.</param>
/// <param name="Cliente">Como lo conoce la empresa.</param>
/// <param name="Rfc">null si el cliente no tenía datos fiscales al guardarla.</param>
/// <param name="Total">En pesos, como texto: "1234.50".</param>
public sealed record FacturaDeListaDto(
    Guid Id,
    EstadoDeFactura Estado,
    string? Folio,
    DateTimeOffset CreadaEn,
    string Cliente,
    string? Rfc,
    string MetodoPago,
    string Total)
{
    internal static FacturaDeListaDto De(Factura f) =>
        new(
            f.Id,
            f.Estado,
            f.Emision?.FolioCompleto,
            f.CreadoEn,
            f.NombreDelCliente,
            f.Rfc?.Valor,
            f.MetodoPago,
            MontoEnTexto.Escribir(f.Total));
}

/// <summary>La sucursal o la serie elegida, aunque ya esté desactivada.</summary>
public sealed record ElegidaDto(Guid Id, string Nombre);

/// <param name="Id">null en una factura global.</param>
public sealed record ClienteDeFacturaDto(Guid? Id, string Nombre, string? Rfc, string? NombreFiscal);

/// <summary>Un descuento, de una partida o sobre el total (RF-FAC-12).</summary>
/// <param name="Valor">Como texto: "10" es 10 % o $10.00, según el tipo. Vacío es sin descuento.</param>
public sealed record DescuentoCapturado(TipoDeDescuento Tipo, string? Valor)
{
    internal static DescuentoCapturado? De(DescuentoPorCalcular? d) => d is null
        ? null
        : new(
            d.Tipo,
            d.Tipo == TipoDeDescuento.Porcentaje
                ? d.Valor.ToString("0.######", CultureInfo.InvariantCulture)
                : MontoEnTexto.Escribir(d.Valor));
}

/// <param name="Descripcion">La copia guardada; puede diferir de la del catálogo.</param>
/// <param name="Cantidad">Como texto, con hasta seis decimales.</param>
/// <param name="ValorUnitario">En pesos, antes de impuestos, como texto.</param>
/// <param name="Importe">Antes de descuentos.</param>
/// <param name="Descuento">El que se capturó en ella; null si no tiene.</param>
/// <param name="Descontado">En pesos: el suyo más lo que le toca del descuento sobre el total, como va en el CFDI.</param>
public sealed record PartidaDto(
    Guid ProductoId,
    string Descripcion,
    string? NumeroIdentificacion,
    string Cantidad,
    string ValorUnitario,
    string Importe,
    DescuentoCapturado? Descuento,
    string Descontado)
{
    internal static PartidaDto De(PartidaDeFactura p) =>
        new(
            p.ProductoId!.Value,
            p.Descripcion,
            p.NumeroIdentificacion,
            p.Cantidad.ToString("0.######", CultureInfo.InvariantCulture),
            MontoEnTexto.Escribir(p.ValorUnitario),
            MontoEnTexto.Escribir(p.Importe),
            DescuentoCapturado.De(p.DescuentoPropio),
            MontoEnTexto.Escribir(p.Descuento));
}

/// <summary>Una venta de la factura global (RF-FAC-14).</summary>
/// <param name="Total">En pesos, con su IVA incluido, como texto.</param>
public sealed record VentaDto(string Folio, string Total, IvaDeVenta Iva)
{
    internal static VentaDto De(PartidaDeFactura p) =>
        new(p.NumeroIdentificacion!, MontoEnTexto.Escribir(p.Importe + p.Impuestos.Sum(i => i.Importe ?? 0m)), VentaDeGlobal.Iva(p));
}

/// <summary>Lo que solo lleva la factura global: el periodo y sus ventas (RF-FAC-14).</summary>
/// <param name="Mes">De 1 a 12.</param>
public sealed record GlobalDto(Periodicidad Periodicidad, int Mes, int Anio, IReadOnlyList<VentaDto> Ventas);

/// <summary>Lo trasladado de un impuesto a una tasa en toda la factura.</summary>
/// <param name="Impuesto">Su clave en <c>c_Impuesto</c>; el IVA es 002.</param>
/// <param name="Factor">Tasa o Exento.</param>
/// <param name="Tasa">"0.160000" es 16 %; null si es exento.</param>
/// <param name="Importe">null si es exento.</param>
public sealed record TrasladoDto(string Impuesto, string Factor, string? Tasa, string Base, string? Importe);

/// <summary>Lo retenido de un impuesto en toda la factura.</summary>
public sealed record RetencionDto(string Impuesto, string Importe);

/// <summary>Los totales, que solo calcula el servidor (RF-FIS-02). En pesos, como texto.</summary>
/// <param name="Subtotal">Antes de descuentos.</param>
/// <param name="Descuento">La suma de todos, "0.00" si no hay.</param>
public sealed record TotalesDto(
    string Subtotal,
    string Descuento,
    IReadOnlyList<TrasladoDto> Traslados,
    IReadOnlyList<RetencionDto> Retenciones,
    string Total)
{
    internal static TotalesDto De(DocumentoCalculado d) =>
        new(
            MontoEnTexto.Escribir(d.Subtotal),
            MontoEnTexto.Escribir(d.Descuento),
            [
                .. d.Traslados.Select(t => new TrasladoDto(
                    t.Impuesto,
                    t.Factor,
                    t.Tasa?.ToString("0.000000", CultureInfo.InvariantCulture),
                    MontoEnTexto.Escribir(t.Base),
                    t.Importe is { } importe ? MontoEnTexto.Escribir(importe) : null)),
            ],
            [.. d.Retenciones.Select(r => new RetencionDto(r.Impuesto, MontoEnTexto.Escribir(r.Importe)))],
            MontoEnTexto.Escribir(d.Total));
}

/// <param name="Folio">Con el prefijo de su serie, "F12".</param>
/// <param name="Fecha">La hora local del lugar de expedición, sin zona horaria, como va en el CFDI.</param>
public sealed record EmisionDto(string Folio, DateTime Fecha);

/// <summary>El PAC con el que se timbra.</summary>
public sealed record PacDeFacturaDto(string Nombre, AmbienteDelPac Ambiente);

/// <param name="Uuid">El folio fiscal.</param>
/// <param name="Fecha">La hora del centro de México, sin zona horaria, como va en el timbre.</param>
public sealed record TimbreDto(Guid Uuid, DateTime Fecha);

/// <summary>Cómo va el timbrado de una factura emitida que todavía no tiene timbre (RF-FAC-04).</summary>
/// <param name="Codigo">El del rechazo; null si no la rechazó.</param>
/// <param name="Mensaje">Por qué la rechazó el PAC, o por qué falló el último intento; null si no ha fallado.</param>
/// <param name="ProximoIntentoEn">Cuándo se le vuelve a preguntar al PAC; null si ya se sabe que no la timbró.</param>
/// <param name="VenceEn">Hasta cuándo acepta el SAT su fecha.</param>
/// <param name="Pausa">Por qué no se le manda nada al PAC, como que la cuenta no tiene timbres; null si trabaja normal.</param>
public sealed record SeguimientoDto(
    string? Codigo, string? Mensaje, int Intentos, DateTimeOffset? ProximoIntentoEn, DateTimeOffset? VenceEn, string? Pausa);

/// <param name="Emision">null si es borrador.</param>
/// <param name="RetencionDeIsrQuitada">Le tocaba retención de ISR y quien factura la quitó (RF-FIS-03).</param>
/// <param name="Global">Solo en una factura global; null en las demás.</param>
/// <param name="Partidas">Vacía en una factura global, que en su lugar lleva ventas.</param>
/// <param name="Descuento">El que se capturó sobre el total; null si no tiene.</param>
/// <param name="Pac">Con el que se timbra o se timbraría; null si la empresa no ha configurado el suyo.</param>
/// <param name="Timbre">Solo en una Timbrada.</param>
/// <param name="Seguimiento">Solo en una PorTimbrar, Rechazada o Vencida.</param>
/// <param name="MotivoDeDescarte">Solo en una Descartada.</param>
/// <param name="PuedeCorregirse">
/// Ya tiene folio y se sabe que no está timbrada: se puede editar, timbrar otra vez con el mismo folio o descartar.
/// </param>
/// <param name="Avisos">
/// Lo que hoy impediría timbrar un borrador o una que se puede corregir, en palabras de quien factura; vacía si está lista.
/// </param>
public sealed record FacturaDto(
    Guid Id,
    EstadoDeFactura Estado,
    EmisionDto? Emision,
    DateTimeOffset CreadaEn,
    ElegidaDto Sucursal,
    ElegidaDto Serie,
    ClienteDeFacturaDto Cliente,
    string UsoCfdi,
    string MetodoPago,
    string FormaPago,
    string? Observaciones,
    bool RetencionDeIsrQuitada,
    GlobalDto? Global,
    IReadOnlyList<PartidaDto> Partidas,
    DescuentoCapturado? Descuento,
    TotalesDto Totales,
    PacDeFacturaDto? Pac,
    TimbreDto? Timbre,
    SeguimientoDto? Seguimiento,
    string? MotivoDeDescarte,
    bool PuedeCorregirse,
    IReadOnlyList<string> Avisos);

/// <summary>Una partida como se captura.</summary>
/// <param name="Cantidad">Como texto, con hasta seis decimales: "2.5".</param>
/// <param name="ValorUnitario">
/// En pesos, antes de impuestos, como texto: "1,234.50". Sin él se usa el del catálogo; otro distinto exige CambiarPrecios.
/// </param>
/// <param name="Descuento">También exige CambiarPrecios (RF-FAC-12).</param>
public sealed record PartidaCapturada(
    Guid? ProductoId, string? Cantidad, string? ValorUnitario, DescuentoCapturado? Descuento = null);

/// <summary>Una factura como se captura.</summary>
/// <param name="UsoCfdi">Su clave en <c>c_UsoCFDI</c>; se propone el del cliente.</param>
/// <param name="MetodoPago">PUE o PPD.</param>
/// <param name="FormaPago">Su clave en <c>c_FormaPago</c>; 99 si es PPD.</param>
/// <param name="QuitarRetencionDeIsr">Sin la retención de ISR que se propone (RF-FIS-03); no cuenta si no le toca.</param>
/// <param name="Descuento">Sobre el total, después de los de las partidas; también exige CambiarPrecios (RF-FAC-12).</param>
public sealed record FacturaCapturada(
    Guid? SucursalId,
    Guid? SerieId,
    Guid? ClienteId,
    string? UsoCfdi,
    string? MetodoPago,
    string? FormaPago,
    string? Observaciones,
    IReadOnlyList<PartidaCapturada?>? Partidas,
    bool QuitarRetencionDeIsr = false,
    DescuentoCapturado? Descuento = null);

/// <summary>Una partida en la bitácora.</summary>
public sealed record PartidaEnBitacora(
    Guid? ProductoId,
    string Descripcion,
    string? NumeroIdentificacion,
    string ClaveProdServ,
    string ClaveUnidad,
    string ObjetoImp,
    string Cantidad,
    string ValorUnitario,
    string Importe,
    DescuentoCapturado? DescuentoPropio,
    string Descuento,
    string Impuestos);

/// <summary>La factura en la bitácora (RF-NUC-05), con todo lo que se guarda de ella.</summary>
public sealed record FacturaEnBitacora(
    EstadoDeFactura Estado,
    string? Folio,
    DateTime? FechaDeExpedicion,
    Guid SucursalId,
    Guid SerieId,
    Guid? ClienteId,
    string Cliente,
    string? Rfc,
    string? NombreFiscal,
    string? RegimenFiscal,
    string? CodigoPostal,
    string UsoCfdi,
    string MetodoPago,
    string FormaPago,
    string? Observaciones,
    bool RetencionDeIsrQuitada,
    string? PeriodoGlobal,
    string Subtotal,
    DescuentoCapturado? DescuentoDelTotal,
    string Descuento,
    string Total,
    IReadOnlyList<PartidaEnBitacora> Partidas)
{
    internal static FacturaEnBitacora De(Factura f) =>
        new(
            f.Estado,
            f.Emision?.FolioCompleto,
            f.Emision?.Fecha,
            f.SucursalId,
            f.SerieId,
            f.ClienteId,
            f.NombreDelCliente,
            f.Rfc?.Valor,
            f.NombreFiscal,
            f.RegimenFiscal,
            f.CodigoPostal,
            f.UsoCfdi,
            f.MetodoPago,
            f.FormaPago,
            f.Observaciones,
            f.RetencionDeIsrQuitada,
            f.Global is { } g ? $"{g.Periodicidad} {g.Anio}-{g.ClaveDeMes}" : null,
            MontoEnTexto.Escribir(f.Subtotal),
            DescuentoCapturado.De(f.DescuentoDelTotal),
            MontoEnTexto.Escribir(f.Descuento),
            MontoEnTexto.Escribir(f.Total),
            [.. f.Partidas.Select(De)]);

    /// <summary>Compara también las partidas, una por una: así se sabe si una edición cambió algo.</summary>
    public bool Equals(FacturaEnBitacora? otra) =>
        otra is not null
        && (Folio, FechaDeExpedicion) == (otra.Folio, otra.FechaDeExpedicion)
        && (Estado, SucursalId, SerieId, ClienteId, Cliente, Rfc) == (otra.Estado, otra.SucursalId, otra.SerieId, otra.ClienteId, otra.Cliente, otra.Rfc)
        && (NombreFiscal, RegimenFiscal, CodigoPostal) == (otra.NombreFiscal, otra.RegimenFiscal, otra.CodigoPostal)
        && (UsoCfdi, MetodoPago, FormaPago, Observaciones) == (otra.UsoCfdi, otra.MetodoPago, otra.FormaPago, otra.Observaciones)
        && (RetencionDeIsrQuitada, Subtotal, Total) == (otra.RetencionDeIsrQuitada, otra.Subtotal, otra.Total)
        && PeriodoGlobal == otra.PeriodoGlobal
        && (DescuentoDelTotal, Descuento) == (otra.DescuentoDelTotal, otra.Descuento)
        && Partidas.SequenceEqual(otra.Partidas);

    public override int GetHashCode() => (ClienteId, Total).GetHashCode();

    private static PartidaEnBitacora De(PartidaDeFactura p) =>
        new(
            p.ProductoId,
            p.Descripcion,
            p.NumeroIdentificacion,
            p.ClaveProdServ,
            p.ClaveUnidad,
            p.ObjetoImp,
            MontoEnTexto.Escribir(p.Cantidad),
            MontoEnTexto.Escribir(p.ValorUnitario),
            MontoEnTexto.Escribir(p.Importe),
            DescuentoCapturado.De(p.DescuentoPropio),
            MontoEnTexto.Escribir(p.Descuento),
            string.Join(", ", p.Impuestos.Select(i =>
                $"{i.Tipo} {i.Impuesto} {i.Factor} {i.Tasa?.ToString("0.000000", CultureInfo.InvariantCulture)}".TrimEnd())));
}

internal static class ErroresDeFacturas
{
    public static ErrorNoEncontrado NoExiste() => new("La factura no existe.");

    /// <summary>De una factura que ya tiene folio.</summary>
    public static ErrorDeConflicto NoSePuedeCambiar(Factura factura) =>
        new(factura.Estado == EstadoDeFactura.Descartada
            ? $"La factura {factura.Emision!.FolioCompleto} se descartó y no se puede cambiar."
            : $"La factura ya se emitió con el folio {factura.Emision!.FolioCompleto} y no se puede cambiar.");
}
