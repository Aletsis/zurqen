using Microsoft.Extensions.Logging;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Aplicacion.Archivos;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Dominio.Bitacora;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Contratos.Tareas;

namespace Zurqen.Facturacion.Aplicacion.Timbrado;

/// <summary>Lo que pasó con el PAC, en la bitácora (RF-NUC-05).</summary>
public sealed record TimbradoEnBitacora(EstadoDeFactura Estado, string? Folio, Guid? Uuid, string? Codigo, string? Mensaje)
{
    internal static TimbradoEnBitacora De(Factura f, Guid? uuid = null) =>
        new(f.Estado, f.Emision?.FolioCompleto, uuid, f.CodigoDelPac, f.MensajeDelPac);
}

/// <summary>Por qué se detuvo o se reanudó una cuenta, en la bitácora.</summary>
public sealed record PausaEnBitacora(string Proveedor, AmbienteDelPac Ambiente, string? Motivo);

/// <summary>
/// Le manda al PAC lo que está por timbrar en la empresa (RF-FAC-03 y RF-FAC-04; S3, D2 y D3). Cada factura lleva dos
/// transacciones: una anota el intento y otra guarda la respuesta. Entre las dos se llama al PAC, sin nada bloqueado. Si el Worker
/// se cae a la mitad, se vuelve a mandar el mismo XML y el PAC regresa el timbre que ya tenía.
/// </summary>
public sealed class TimbrarPendientes(
    ITimbradoRepositorio repositorio,
    IProveedoresDePac proveedores,
    CredencialesDelPac credenciales,
    ArchivosDeFactura archivos,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj,
    ILogger<TimbrarPendientes> registro)
    : ITareaPorEmpresa
{
    /// <summary>Menos que <see cref="Reintentos.Reserva"/>: la respuesta se guarda antes de que otro Worker tome la factura.</summary>
    internal static TimeSpan EsperaMaxima => TimeSpan.FromMinutes(1);

    public async Task EjecutarAsync(CancellationToken ct)
    {
        await OlvidarCuentasTerminadasAsync(ct);
        while (await repositorio.TomarSiguienteAsync(reloj.GetUtcNow(), ct) is { } turno)
        {
            if (!await AtenderAsync(turno, ct))
            {
                return;
            }
        }
    }

    /// <summary>false: el PAC no contesta, y seguir con las demás solo sumaría esperas.</summary>
    private async Task<bool> AtenderAsync(FacturaEnTurno turno, CancellationToken ct)
    {
        var (factura, cuenta, comprobante) = turno;
        var ahora = reloj.GetUtcNow();
        if (factura.Estado == EstadoDeFactura.PorTimbrar && factura.VenceEn <= ahora)
        {
            var antes = TimbradoEnBitacora.De(factura);
            factura.Vencer();
            Registrar(AccionesDeFacturacion.FacturaVencida, factura, antes);
            if (cuenta.MotivoDePausa is not null)
            {
                await GuardarAsync(ct);
                return true;
            }
        }

        factura.IniciarIntento(ahora);
        await GuardarAsync(ct);

        // Con qué se preguntó: al volver, la base puede tener otra cosa.
        var (vencida, reserva, secreto) = (factura.Estado == EstadoDeFactura.Vencida, factura.IntentoEnCursoHasta, cuenta.Secreto);
        var respuesta = await PreguntarAsync(cuenta, new CfdiParaElPac(comprobante.Xml, comprobante.Solicitud), vencida, factura.Id, ct);
        await ResolverAsync(factura.Id, reserva, secreto, respuesta, ct);
        return respuesta is not RespuestaDelPac.SinRespuesta;
    }

    /// <summary>A la vencida solo se le busca su timbre: el SAT ya no acepta su fecha.</summary>
    private async Task<RespuestaDelPac> PreguntarAsync(
        CuentaDePac cuenta, CfdiParaElPac cfdi, bool vencida, Guid facturaId, CancellationToken ct)
    {
        if (proveedores.Buscar(cuenta.Proveedor, cuenta.Ambiente) is not { } proveedor)
        {
            return new RespuestaDelPac.CuentaConProblema(
                $"Este servidor ya no ofrece el PAC {cuenta.Proveedor} en el ambiente de la cuenta.");
        }

        if (credenciales.Abrir(cuenta) is not { } acceso)
        {
            return new RespuestaDelPac.CuentaConProblema(MensajesDePac.CredencialesIlegibles);
        }

        using var limite = new CancellationTokenSource(EsperaMaxima, reloj);
        using var espera = CancellationTokenSource.CreateLinkedTokenSource(ct, limite.Token);
        try
        {
            return vencida
                ? await proveedor.BuscarAsync(cfdi, acceso, espera.Token)
                : await proveedor.TimbrarAsync(cfdi, acceso, espera.Token);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            // Pudo haber timbrado antes de fallar.
            registro.LogError(e, "Falló la llamada al PAC {Proveedor} con la factura {FacturaId}.", proveedor.Clave, facturaId);
            return new RespuestaDelPac.SinRespuesta($"{proveedor.Nombre} no contestó.");
        }
    }

    private async Task ResolverAsync(
        Guid facturaId, DateTimeOffset? reserva, SecretoCifrado? secretoUsado, RespuestaDelPac respuesta, CancellationToken ct)
    {
        var (factura, cuenta, comprobante) = await repositorio.ObtenerParaResolverAsync(facturaId, ct);
        // Tardó de más y otro Worker ya la tiene o la resolvió: solo un timbre se guarda de todos modos.
        if (!factura.EsperaAlPac || (factura.IntentoEnCursoHasta != reserva && respuesta is not RespuestaDelPac.Timbrado))
        {
            registro.LogWarning("La respuesta del PAC a la factura {FacturaId} llegó tarde y no se usó.", facturaId);
            return;
        }

        var antes = TimbradoEnBitacora.De(factura);
        switch (respuesta)
        {
            case RespuestaDelPac.Timbrado(var xml):
                GuardarTimbre(factura, comprobante, xml, antes);
                break;
            case RespuestaDelPac.Rechazado(var codigo, var motivo) when factura.Estado == EstadoDeFactura.PorTimbrar:
                factura.Rechazar(codigo, motivo);
                Registrar(AccionesDeFacturacion.FacturaRechazada, factura, antes);
                break;
            case RespuestaDelPac.NoEncontrado when factura.Estado == EstadoDeFactura.Vencida:
                factura.ConfirmarSinTimbre();
                Registrar(AccionesDeFacturacion.FacturaSinTimbre, factura, antes);
                break;
            case RespuestaDelPac.CuentaConProblema(var motivo):
                factura.SoltarIntento();
                Pausar(cuenta, secretoUsado, motivo);
                break;
            case RespuestaDelPac.SinRespuesta(var motivo):
                factura.AplazarIntento(motivo, reloj.GetUtcNow());
                break;
            default:
                factura.AplazarIntento("El PAC contestó algo que no se esperaba.", reloj.GetUtcNow());
                break;
        }

        await GuardarAsync(ct);
        if (factura.Estado == EstadoDeFactura.Timbrada)
        {
            await GuardarArchivosAsync(facturaId, ct);
        }
    }

    /// <summary>
    /// Ya con el timbre confirmado: sin disco o con un PDF que no sale, la factura sigue timbrada y sus archivos se hacen al
    /// descargarla (RF-FAC-06).
    /// </summary>
    private async Task GuardarArchivosAsync(Guid facturaId, CancellationToken ct)
    {
        try
        {
            await archivos.GuardarAsync(facturaId, ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            registro.LogError(e, "No se guardaron el XML y el PDF de la factura {FacturaId}; se harán al descargarla.", facturaId);
        }
    }

    private void GuardarTimbre(Factura factura, Comprobante comprobante, byte[] xml, TimbradoEnBitacora antes)
    {
        var timbre = comprobante.Solicitud is null
            ? TimbreFiscal.Leer(xml, comprobante.Xml)
            : TimbreFiscal.LeerSelladoPorElPac(xml, comprobante.Xml);
        if (timbre.Error is { } error)
        {
            registro.LogError("El timbre de la factura {FacturaId} no se aceptó: {Motivo}", factura.Id, error.Mensaje);
            factura.AplazarIntento(error.Mensaje, reloj.GetUtcNow());
            return;
        }

        factura.Timbrar();
        repositorio.Agregar(Timbre.Crear(factura.Id, comprobante.Id, timbre.Valor));
        bitacora.Registrar(
            AccionesDeFacturacion.FacturaTimbrada,
            AccionesDeFacturacion.EntidadFactura,
            factura.Id,
            antes,
            TimbradoEnBitacora.De(factura, timbre.Valor.Uuid));
    }

    private void Pausar(CuentaDePac cuenta, SecretoCifrado? secretoUsado, string motivo)
    {
        // Si mientras contestaba alguien guardó otras credenciales, el problema es de las anteriores.
        if (cuenta.Secreto?.Sobre.AsSpan().SequenceEqual(secretoUsado?.Sobre) == false)
        {
            return;
        }

        cuenta.Pausar(motivo, reloj.GetUtcNow());
        bitacora.Registrar(
            AccionesDeFacturacion.PacDetenido,
            AccionesDeFacturacion.EntidadCuentaDePac,
            cuenta.Id,
            despues: new PausaEnBitacora(cuenta.Proveedor, cuenta.Ambiente, cuenta.MotivoDePausa));
    }

    /// <summary>RNF-SEG-03: una contraseña que ya no hace falta no se guarda.</summary>
    private async Task OlvidarCuentasTerminadasAsync(CancellationToken ct)
    {
        var terminadas = await repositorio.ListarCuentasTerminadasAsync(ct);
        foreach (var cuenta in terminadas)
        {
            cuenta.OlvidarCredenciales();
            bitacora.Registrar(
                AccionesDeFacturacion.CredencialesOlvidadas,
                AccionesDeFacturacion.EntidadCuentaDePac,
                cuenta.Id,
                CuentaDePacEnBitacora.De(cuenta));
        }

        if (terminadas.Count > 0)
        {
            await GuardarAsync(ct);
        }
    }

    private void Registrar(string accion, Factura factura, TimbradoEnBitacora antes) =>
        bitacora.Registrar(accion, AccionesDeFacturacion.EntidadFactura, factura.Id, antes, TimbradoEnBitacora.De(factura));

    private async Task GuardarAsync(CancellationToken ct)
    {
        if ((await unidadDeTrabajo.GuardarCambiosAsync(ct)).Error is { } error)
        {
            throw new InvalidOperationException($"No se pudo guardar el timbrado: {error.Mensaje}");
        }
    }
}
