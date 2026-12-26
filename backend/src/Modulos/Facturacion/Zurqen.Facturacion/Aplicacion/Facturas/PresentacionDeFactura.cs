using Zurqen.Comercial.Contratos.Clientes;
using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Fiscal.Contratos.Cfdi;
using Zurqen.Nucleo.Contratos.Certificados;
using Zurqen.Nucleo.Contratos.Empresas;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Contratos.Sucursales;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>
/// La factura como se muestra, con lo que hoy impediría timbrarla (RF-FAC-01). Los avisos no impiden guardar el borrador: se
/// puede dejar a medias y corregir después, por ejemplo cuando el cliente mande sus datos fiscales.
/// </summary>
public sealed class PresentacionDeFactura(
    IConsultaEmpresa empresa,
    IConsultaSucursales sucursales,
    IConsultaSeries series,
    IConsultaCertificados certificados,
    IConsultaClientes clientes,
    IConsultaProductos productos,
    IReglasDelCfdi reglas,
    IHoraDeExpedicion hora,
    IFacturasRepositorio facturas,
    ICuentasDePacRepositorio cuentas,
    IProveedoresDePac proveedores,
    TimeProvider reloj)
{
    public async Task<FacturaDto> DtoAsync(Factura factura, CancellationToken ct)
    {
        // Sucursales, series, clientes y productos se desactivan, nunca se borran: siempre están.
        var sucursal = (await sucursales.ObtenerAsync(factura.SucursalId, ct))!;
        var serie = (await series.ObtenerAsync(factura.SerieId, ct))!;
        // Lo que todavía se puede cambiar se timbraría con el PAC de hoy; lo demás conserva el suyo.
        var cuenta = factura.SePuedeCambiar || factura.CuentaDePacId is null
            ? await cuentas.ObtenerActivaAsync(ct)
            : await cuentas.ObtenerAsync(factura.CuentaDePacId.Value, ct);
        return new FacturaDto(
            factura.Id,
            factura.Estado,
            factura.Emision is { } e ? new EmisionDto(e.FolioCompleto, e.Fecha) : null,
            factura.CreadoEn,
            new ElegidaDto(sucursal.Id, sucursal.Nombre),
            new ElegidaDto(serie.Id, serie.Prefijo),
            new ClienteDeFacturaDto(factura.ClienteId, factura.NombreDelCliente, factura.Rfc?.Valor, factura.NombreFiscal),
            factura.UsoCfdi,
            factura.MetodoPago,
            factura.FormaPago,
            factura.Observaciones,
            factura.RetencionDeIsrQuitada,
            factura.Global is { } periodo
                ? new GlobalDto(periodo.Periodicidad, periodo.Mes, periodo.Anio, [.. factura.Partidas.Select(VentaDto.De)])
                : null,
            factura.Global is null ? [.. factura.Partidas.Select(PartidaDto.De)] : [],
            DescuentoCapturado.De(factura.DescuentoDelTotal),
            TotalesDto.De(factura.Documento),
            cuenta is null ? null : new PacDeFacturaDto(NombreDelPac(cuenta), cuenta.Ambiente),
            factura.Estado == EstadoDeFactura.Timbrada ? await facturas.ObtenerTimbreAsync(factura.Id, ct) : null,
            Seguimiento(factura, cuenta),
            factura.MotivoDeDescarte,
            factura.SePuedeCorregir,
            factura.SePuedeCambiar ? await AvisosAsync(factura, sucursal, serie, ct) : []);
    }

    private string NombreDelPac(CuentaDePac cuenta) =>
        proveedores.Todos.SingleOrDefault(p => p.Clave == cuenta.Proveedor)?.Nombre ?? cuenta.Proveedor;

    private static SeguimientoDto? Seguimiento(Factura f, CuentaDePac? cuenta) =>
        f.Estado is EstadoDeFactura.PorTimbrar or EstadoDeFactura.Rechazada or EstadoDeFactura.Vencida
            ? new SeguimientoDto(
                f.CodigoDelPac, f.MensajeDelPac, f.Intentos, f.ProximoIntentoEn, f.VenceEn, f.EsperaAlPac ? cuenta?.MotivoDePausa : null)
            : null;

    /// <summary>Lo que hoy impide timbrar una factura que se puede cambiar; vacía si está lista.</summary>
    public async Task<IReadOnlyList<string>> AvisosAsync(Factura factura, CancellationToken ct) =>
        await AvisosAsync(
            factura,
            (await sucursales.ObtenerAsync(factura.SucursalId, ct))!,
            (await series.ObtenerAsync(factura.SerieId, ct))!,
            ct);

    private async Task<IReadOnlyList<string>> AvisosAsync(
        Factura factura, SucursalDeEmpresa sucursal, SerieDeEmpresa serie, CancellationToken ct)
    {
        var conFolio = factura.Emision is not null;
        string?[] avisos =
        [
            .. factura.ClienteId is { } clienteId ? await DelClienteAsync(factura, clienteId, ct) : DeLaSucursal(factura, sucursal),
            // La que ya tiene folio no puede cambiar de sucursal ni de serie: se termina con las suyas.
            sucursal.Activa || conFolio ? null : $"La sucursal {sucursal.Nombre} está desactivada. Elige otra.",
            serie.Activa || conFolio ? null : $"La serie {serie.Prefijo} está desactivada. Elige otra.",
            .. await DelPacAsync(ct),
            .. await DeLosProductosAsync(factura, ct),
            .. await DeLasReglasAsync(factura, sucursal, ct),
        ];
        return [.. avisos.OfType<string>()];
    }

    /// <summary>Una cuenta en pausa no impide emitir: la factura espera a que se arregle.</summary>
    private async Task<IEnumerable<string?>> DelPacAsync(CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerActivaAsync(ct);
        var proveedor = cuenta is null ? null : proveedores.Buscar(cuenta.Proveedor, cuenta.Ambiente);
        return
        [
            // Si el sello lo pone el PAC, usa el CSD que la empresa subió en su portal.
            proveedor is IProveedorQueSella ? null : (await certificados.RevisarCsdAsync(ct))?.Mensaje,
            (cuenta, proveedor) switch
            {
                (null, _) => "Falta configurar el PAC con el que se timbra. Hazlo en Configuración › PAC.",
                (_, null) => $"{NombreDelPac(cuenta)} ya no está disponible en este servidor. Elige otro en Configuración › PAC.",
                _ => null,
            },
        ];
    }

    private static string GuardaOtraVez(Factura factura) => factura.Emision is null
        ? "Guarda otra vez el borrador para usar los datos nuevos."
        : "Oprime Corregir y guárdala otra vez para usar los datos nuevos.";

    /// <summary>RF-FAC-14: el público en general lleva el código postal de donde se expide.</summary>
    private static IEnumerable<string?> DeLaSucursal(Factura factura, SucursalDeEmpresa sucursal) =>
    [
        factura.CodigoPostal == sucursal.CodigoPostal
            ? null
            : $"El código postal de {sucursal.Nombre} cambió. {GuardaOtraVez(factura)}",
    ];

    private async Task<IEnumerable<string?>> DelClienteAsync(Factura factura, Guid clienteId, CancellationToken ct)
    {
        var actual = (await clientes.ObtenerAsync(clienteId, ct))!;
        return
        [
            actual.Activo ? null : $"{actual.Nombre} está dado de baja. Elige otro cliente.",
            (factura.Cliente.Receptor, ClienteDeFactura.De(actual).Receptor) switch
            {
                (null, null) => $"{actual.Nombre} no tiene datos fiscales. Captúralos en Comercial › Clientes.",
                var (guardado, vigente) when guardado != vigente =>
                    $"Los datos fiscales de {actual.Nombre} cambiaron. {GuardaOtraVez(factura)}",
                _ => null,
            },
        ];
    }

    private async Task<IEnumerable<string?>> DeLosProductosAsync(Factura factura, CancellationToken ct)
    {
        if (factura.Global is not null)
        {
            return [];
        }

        var copias = factura.Partidas.Select(p => p.Producto).DistinctBy(p => p.Id).ToList();
        var actuales = (await productos.ObtenerAsync([.. copias.Select(p => p.Id!.Value)], ct)).ToDictionary(p => p.Id);
        var retenciones = new RetencionesDeFactura(
            await empresa.ObtenerEmisorAsync(ct), factura.Rfc, factura.RetencionDeIsrQuitada);
        return copias.Select(copia => actuales[copia.Id!.Value] switch
        {
            { Activo: false } => $"{copia.Descripcion} está dado de baja. Quita esa partida o elige otro producto.",
            var actual when !(ProductoDeFactura.De(actual) with { Retenciones = copia.Retenciones }).Equals(copia) =>
                $"Los datos de {copia.Descripcion} cambiaron en el catálogo. {GuardaOtraVez(factura)}",
            // Cambió su tipo de retención, o el régimen o la marca de la empresa.
            var actual when !retenciones.De(actual).SequenceEqual(copia.Retenciones) =>
                $"Las retenciones de {copia.Descripcion} cambiaron. {GuardaOtraVez(factura)}",
            _ => null,
        });
    }

    /// <summary>RF-FIS-04 y 05, con la copia guardada y en la fecha que llevaría el CFDI. Sin datos fiscales no hay qué revisar todavía.</summary>
    private async Task<IEnumerable<string>> DeLasReglasAsync(Factura factura, SucursalDeEmpresa sucursal, CancellationToken ct)
    {
        if (factura.Cliente.Receptor is not { } receptor)
        {
            return [];
        }

        // Si el código postal no está en el catálogo, las reglas lo dicen: aquí solo hace falta una fecha.
        var fecha = await hora.AhoraAsync(sucursal.CodigoPostal, ct) is { } local
            ? DateOnly.FromDateTime(local)
            : FechaDeMexico.Hoy(reloj);
        var emisor = await empresa.ObtenerEmisorAsync(ct);
        // Las ventas de una factura global solo difieren en su IVA: basta con una de cada uno, y así un aviso no sale dos mil veces.
        var partidas = factura.Global is null ? factura.Partidas : [.. factura.Partidas.DistinctBy(VentaDeGlobal.Iva)];
        var error = await reglas.RevisarAsync(
            new DatosDelCfdi(
                fecha,
                new EmisorDelCfdi(emisor.Rfc, emisor.RegimenFiscal, sucursal.CodigoPostal, emisor.EstimuloFronterizo),
                new ReceptorDelCfdi(receptor.Rfc, receptor.RegimenFiscal, receptor.CodigoPostal, factura.UsoCfdi),
                factura.MetodoPago,
                factura.FormaPago,
                [
                    .. partidas.Select(p => p.Producto).Select(p =>
                        new ClavesDePartida(p.ClaveProdServ, p.ClaveUnidad, p.ObjetoImp, p.Traslados, p.Retenciones)),
                ]),
            ct);
        IEnumerable<string> delPeriodo = factura.Global?.Revisar(fecha) is { } motivo ? [motivo] : [];
        return error is null
            ? delPeriodo
            : delPeriodo.Concat(error.Errores.SelectMany(e => e.Value.Select(mensaje => DondeEsta(e.Key, factura, sucursal, partidas) + mensaje)));
    }

    /// <summary>De "partidas.0.claveUnidad" a "Partida 1 (Laptop): ".</summary>
    private static string DondeEsta(
        string campo, Factura factura, SucursalDeEmpresa sucursal, IReadOnlyList<PartidaDeFactura> partidas) =>
        campo.Split('.') switch
        {
            ["emisor", "codigoPostal"] => $"Sucursal {sucursal.Nombre}: ",
            ["emisor", ..] => "Datos fiscales de la empresa: ",
            ["receptor", "usoCfdi"] => string.Empty,
            ["receptor", ..] => $"Datos fiscales de {factura.NombreDelCliente}: ",
            ["partidas", var i, ..] when factura.Global is not null =>
                $"Venta {partidas[int.Parse(i)].NumeroIdentificacion}: ",
            ["partidas", var i, ..] => $"Partida {int.Parse(i) + 1} ({partidas[int.Parse(i)].Descripcion}): ",
            _ => string.Empty,
        };
}
