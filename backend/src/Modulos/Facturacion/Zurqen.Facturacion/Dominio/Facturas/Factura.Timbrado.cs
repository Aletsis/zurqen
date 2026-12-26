using Zurqen.Compartido.Dominio;

namespace Zurqen.Facturacion.Dominio.Facturas;

/// <summary>Lo que le pasa a la factura desde que se emite (RF-FAC-02 a RF-FAC-05 y RF-FAC-11).</summary>
public sealed partial class Factura
{
    public const int LongitudMaximaDelCodigo = 50;
    public const int LongitudMaximaDelMensaje = 1000;
    public const int LongitudMaximaDelDescarte = 500;

    /// <summary>Cuántas veces se ha sellado. El XML que se le manda al PAC es el comprobante con este número.</summary>
    public int Sellados { get; private set; }

    /// <summary>La cuenta con la que se timbra; no cambia aunque la empresa configure otra (RF-FAC-10).</summary>
    public Guid? CuentaDePacId { get; private set; }

    /// <summary>Hasta cuándo acepta el SAT su fecha.</summary>
    public DateTimeOffset? VenceEn { get; private set; }

    /// <summary>Cuántas veces se le ha mandado al PAC este mismo XML.</summary>
    public int Intentos { get; private set; }

    /// <summary>Cuándo le toca al Worker preguntarle algo al PAC; null si no hay nada que preguntar.</summary>
    public DateTimeOffset? ProximoIntentoEn { get; private set; }

    /// <summary>Un Worker la está mandando; si se cae, otro la toma después de esta hora.</summary>
    public DateTimeOffset? IntentoEnCursoHasta { get; private set; }

    /// <summary>El código del rechazo, si lo hay.</summary>
    public string? CodigoDelPac { get; private set; }

    /// <summary>Por qué la rechazó el PAC o por qué falló el último intento.</summary>
    public string? MensajeDelPac { get; private set; }

    public string? MotivoDeDescarte { get; private set; }

    /// <summary>El Worker todavía le tiene que preguntar algo al PAC.</summary>
    public bool EsperaAlPac => ProximoIntentoEn is not null;

    /// <summary>
    /// Se sabe que no está timbrada: es un borrador, el PAC la rechazó o, ya vencida, confirmó que no la tiene. Solo así se puede
    /// editar y sellar (S3, D2).
    /// </summary>
    public bool SePuedeCambiar =>
        Estado is EstadoDeFactura.Borrador or EstadoDeFactura.Rechazada || (Estado == EstadoDeFactura.Vencida && !EsperaAlPac);

    /// <summary>Ya emitida, se puede corregir y volver a emitir con su mismo folio, o descartar.</summary>
    public bool SePuedeCorregir => Emision is not null && SePuedeCambiar;

    /// <summary>
    /// Queda lista para el PAC con el XML que se acaba de sellar (RF-FAC-02). Un borrador recibe su folio; una rechazada o
    /// vencida conserva el que tenía.
    /// </summary>
    public void Emitir(EmisionDeFactura emision, Guid cuentaDePacId, DateTimeOffset ahora)
    {
        ExigirQueSePuedaCambiar();
        if (Emision is { } anterior && (anterior.Serie, anterior.Folio) != (emision.Serie, emision.Folio))
        {
            throw new InvalidOperationException("Una factura que ya tiene folio lo conserva.");
        }

        (PrefijoDeSerie, Folio, FechaDeExpedicion) = (emision.Serie, emision.Folio, emision.Fecha);
        (LugarDeExpedicion, ClaveDeEmision) = (emision.LugarDeExpedicion, emision.Clave);
        Estado = EstadoDeFactura.PorTimbrar;
        Sellados++;
        (CuentaDePacId, VenceEn, Intentos, ProximoIntentoEn) = (cuentaDePacId, ahora + Reintentos.Plazo, 0, ahora);
        (CodigoDelPac, MensajeDelPac) = (null, null);
        ActualizarBusqueda();
    }

    /// <summary>
    /// La reserva para mandarla al PAC. Va en microsegundos exactos, que es lo que guarda PostgreSQL: al volver del PAC se compara
    /// con la guardada, y el reloj de Linux es más fino.
    /// </summary>
    public void IniciarIntento(DateTimeOffset ahora)
    {
        ExigirQueEspereAlPac();
        Intentos++;
        var hasta = ahora + Reintentos.Reserva;
        IntentoEnCursoHasta = hasta.AddTicks(-(hasta.Ticks % TimeSpan.TicksPerMicrosecond));
    }

    /// <summary>Tiene timbre, y desde aquí nada cambia.</summary>
    public void Timbrar()
    {
        ExigirQueEspereAlPac();
        Resolver(EstadoDeFactura.Timbrada, null, null);
    }

    public void Rechazar(string codigo, string motivo)
    {
        ExigirQueEspereAlPac();
        Resolver(EstadoDeFactura.Rechazada, codigo, motivo);
    }

    /// <summary>No se sabe si se timbró: se vuelve a intentar más tarde, a más tardar cuando venza.</summary>
    public void AplazarIntento(string motivo, DateTimeOffset ahora)
    {
        ExigirQueEspereAlPac();
        var siguiente = ahora + Reintentos.Espera(Intentos);
        ProximoIntentoEn = Estado == EstadoDeFactura.PorTimbrar && VenceEn > ahora && siguiente > VenceEn ? VenceEn : siguiente;
        IntentoEnCursoHasta = null;
        (CodigoDelPac, MensajeDelPac) = (null, Cortar(motivo, LongitudMaximaDelMensaje));
    }

    /// <summary>El problema es de la cuenta, no de la factura: no cuenta como intento y sigue en turno para cuando se arregle.</summary>
    public void SoltarIntento()
    {
        ExigirQueEspereAlPac();
        Intentos--;
        IntentoEnCursoHasta = null;
    }

    /// <summary>El SAT ya no acepta su fecha. Sigue en turno: falta que el PAC diga si la había timbrado.</summary>
    public void Vencer()
    {
        ExigirQueEspereAlPac();
        Estado = EstadoDeFactura.Vencida;
        Intentos = 0;
    }

    /// <summary>El PAC confirmó que la vencida no se timbró: ya se puede emitir otra vez.</summary>
    public void ConfirmarSinTimbre()
    {
        if (Estado != EstadoDeFactura.Vencida)
        {
            throw new InvalidOperationException("Solo se confirma en una factura vencida.");
        }

        Resolver(EstadoDeFactura.Vencida, null, null);
    }

    /// <summary>Alguien no quiere esperar al siguiente intento.</summary>
    public void Reintentar(DateTimeOffset ahora)
    {
        ExigirQueEspereAlPac();
        ProximoIntentoEn = ahora;
    }

    public void Descartar(string motivo)
    {
        if (!SePuedeCorregir)
        {
            throw new InvalidOperationException("Solo se descarta una factura que se sabe que no está timbrada.");
        }

        Estado = EstadoDeFactura.Descartada;
        MotivoDeDescarte = motivo;
        // Sus ventas ya pueden ir en otra factura global.
        ventas.Clear();
    }

    private void Resolver(EstadoDeFactura estado, string? codigo, string? mensaje)
    {
        Estado = estado;
        (ProximoIntentoEn, IntentoEnCursoHasta) = (null, null);
        (CodigoDelPac, MensajeDelPac) = (Cortar(codigo, LongitudMaximaDelCodigo), Cortar(mensaje, LongitudMaximaDelMensaje));
    }

    /// <summary>Los textos del PAC no los controlamos: uno largo no debe impedir guardar lo que contestó.</summary>
    private static string? Cortar(string? texto, int maximo) => texto?.Length > maximo ? texto[..maximo] : texto;

    private void ActualizarBusqueda() =>
        Busqueda = TextoDeBusqueda.Normalizar($"{NombreDelCliente} {NombreFiscal} {Rfc} {Emision?.FolioCompleto}").Trim();

    /// <summary>Los casos de uso lo revisan antes, para explicarlo; esto evita que uno lo olvide.</summary>
    private void ExigirQueSePuedaCambiar()
    {
        if (!SePuedeCambiar)
        {
            throw new InvalidOperationException("Una factura que ya se mandó al PAC no se cambia.");
        }
    }

    private void ExigirQueEspereAlPac()
    {
        if (!EsperaAlPac)
        {
            throw new InvalidOperationException("La factura no espera nada del PAC.");
        }
    }
}
