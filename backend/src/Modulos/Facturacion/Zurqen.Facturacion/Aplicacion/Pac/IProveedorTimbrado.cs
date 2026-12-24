using System.Xml.Linq;
using Zurqen.Facturacion.Dominio.Cfdi;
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

/// <summary>Lo que se guardó al emitir, tal cual se le manda al PAC (S3, D2).</summary>
/// <param name="Xml">El CFDI en UTF-8; sin sello si lo pone el PAC.</param>
/// <param name="Solicitud">Lo que se le manda a un <see cref="IProveedorQueSella"/>; null en los demás, que reciben el XML.</param>
public sealed record CfdiParaElPac(byte[] Xml, byte[]? Solicitud);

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

    /// <summary>Timbra lo guardado. Repetirlo con los mismos bytes nunca genera otro CFDI: regresa el timbre que ya tenía.</summary>
    Task<RespuestaDelPac> TimbrarAsync(CfdiParaElPac cfdi, AccesoAlPac acceso, CancellationToken ct);

    /// <summary>Pregunta si ese CFDI ya se timbró, sin timbrarlo.</summary>
    Task<RespuestaDelPac> BuscarAsync(CfdiParaElPac cfdi, AccesoAlPac acceso, CancellationToken ct);

    /// <summary>Comprueba las credenciales sin timbrar nada; null si sirven, o por qué no.</summary>
    /// <param name="emisor">La empresa: hay PAC que solo timbran con el RFC de su cuenta.</param>
    Task<string?> ProbarAsync(AccesoAlPac acceso, EmisorDeFactura emisor, CancellationToken ct);
}

/// <summary>
/// Un PAC que recibe los datos y pone él el sello, con el CSD que la empresa subió en su portal (S3, D1): la empresa no necesita
/// su CSD en ZURQEN.
/// </summary>
public interface IProveedorQueSella : IProveedorTimbrado
{
    /// <summary>Lo que se le mandará, desde el CFDI sin sello. Se guarda al emitir.</summary>
    byte[] Solicitud(XDocument cfdi);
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
