using Zurqen.Facturacion.Dominio.Pac;

namespace Zurqen.Facturacion.Aplicacion.Pac;

/// <summary>
/// Las credenciales ya descifradas. No es un record: su <c>ToString</c> las escribiría si alguien las registrara (RNF-SEG-03).
/// </summary>
/// <param name="usuario">null si entra con token.</param>
/// <param name="secreto">El token o la contraseña.</param>
public sealed class AccesoAlPac(AmbienteDelPac ambiente, FormaDeAcceso forma, string? usuario, string secreto)
{
    public AmbienteDelPac Ambiente => ambiente;

    public FormaDeAcceso Forma => forma;

    public string? Usuario => usuario;

    public string Secreto => secreto;
}

/// <summary>Lo que contestó el PAC (S3, D2). Cada caso lleva a algo distinto, así que ninguno se confunde con otro.</summary>
public abstract record RespuestaDelPac
{
    private RespuestaDelPac()
    {
    }

    /// <summary>Ya tiene timbre: lo acaba de timbrar o lo había timbrado antes.</summary>
    /// <param name="Xml">El CFDI con su timbre, en UTF-8.</param>
    public sealed record Timbrado(byte[] Xml) : RespuestaDelPac;

    /// <summary>El CFDI tiene algo mal y no se timbró: hay que corregirlo.</summary>
    public sealed record Rechazado(string Codigo, string Motivo) : RespuestaDelPac;

    /// <summary>Solo al buscar: el PAC confirma que no lo ha timbrado.</summary>
    public sealed record NoEncontrado : RespuestaDelPac;

    /// <summary>No se sabe si lo timbró: la red falló, tardó de más o contestó algo que no se entiende.</summary>
    public sealed record SinRespuesta(string Motivo) : RespuestaDelPac;

    /// <summary>No lo timbró por la cuenta, no por la factura: sin timbres o con credenciales que no sirven.</summary>
    public sealed record CuentaConProblema(string Motivo) : RespuestaDelPac;
}

/// <summary>
/// Un PAC (RF-FAC-03). Para agregar otro basta registrar su implementación. Una falla de red es <c>SinRespuesta</c>, no una
/// excepción; ni las credenciales ni el XML van a los registros.
/// </summary>
public interface IProveedorTimbrado
{
    /// <summary>Como se guarda en la cuenta; no cambia.</summary>
    string Clave { get; }

    string Nombre { get; }

    IReadOnlyList<AmbienteDelPac> Ambientes { get; }

    IReadOnlyList<FormaDeAcceso> FormasDeAcceso { get; }

    /// <summary>Manda el XML sellado. Repetirlo con los mismos bytes nunca genera otro CFDI: regresa el timbre que ya tenía.</summary>
    Task<RespuestaDelPac> TimbrarAsync(byte[] xml, AccesoAlPac acceso, CancellationToken ct);

    /// <summary>Pregunta si ese XML ya se timbró, sin timbrarlo.</summary>
    Task<RespuestaDelPac> BuscarAsync(byte[] xml, AccesoAlPac acceso, CancellationToken ct);

    /// <summary>Comprueba las credenciales sin timbrar nada; null si sirven, o por qué no.</summary>
    Task<string?> ProbarAsync(AccesoAlPac acceso, CancellationToken ct);
}

/// <summary>Los PAC y ambientes que ofrece este servidor.</summary>
public interface IProveedoresDePac
{
    IReadOnlyList<IProveedorTimbrado> Todos { get; }

    /// <summary>Los que ofrece el PAC y además habilita el servidor.</summary>
    IReadOnlyList<AmbienteDelPac> AmbientesDe(IProveedorTimbrado proveedor);

    /// <summary>null si el servidor ya no ofrece ese PAC o ese ambiente: con él no se timbra.</summary>
    IProveedorTimbrado? Buscar(string clave, AmbienteDelPac ambiente);
}
