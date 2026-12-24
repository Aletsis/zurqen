using Zurqen.Compartido.Dominio;

namespace Zurqen.Facturacion.Dominio.Pac;

/// <summary>Se guarda y viaja por nombre: no se renombra.</summary>
public enum AmbienteDelPac
{
    /// <summary>Lo que se timbra no tiene validez fiscal.</summary>
    Pruebas,

    Produccion,
}

/// <summary>Con qué se identifica la empresa ante su PAC. Se guarda y viaja por nombre.</summary>
public enum FormaDeAcceso
{
    /// <summary>Un token sin vencimiento que da el PAC.</summary>
    Token,

    UsuarioYContrasena,
}

/// <summary>
/// La cuenta de la empresa en un PAC (RF-FAC-10; S3, D10). Hay una activa, con la que se emite. Cambiar de PAC o de ambiente crea
/// otra: lo que ya estaba por timbrar termina con la que tenía, que por eso no se borra.
/// </summary>
public sealed class CuentaDePac : EntidadDeEmpresa
{
    public const int LongitudMaximaDelUsuario = 200;

    /// <summary>Los tokens de los PAC son largos.</summary>
    public const int LongitudMaximaDelSecreto = 4000;

    public const int LongitudMaximaDelMotivo = 500;

    private CuentaDePac(string proveedor, AmbienteDelPac ambiente)
    {
        Proveedor = proveedor;
        Ambiente = ambiente;
    }

    /// <summary>La clave de su <c>IProveedorTimbrado</c>.</summary>
    public string Proveedor { get; private set; }

    public AmbienteDelPac Ambiente { get; private set; }

    public FormaDeAcceso Acceso { get; private set; }

    /// <summary>null si entra con token.</summary>
    public string? Usuario { get; private set; }

    /// <summary>El token o la contraseña, cifrado; null cuando la cuenta ya no se usa.</summary>
    public SecretoCifrado? Secreto { get; private set; }

    public bool Activa { get; private set; } = true;

    /// <summary>Por qué no se le manda nada, como que se quedó sin timbres; null si trabaja normal.</summary>
    public string? MotivoDePausa { get; private set; }

    public DateTimeOffset? PausadaEn { get; private set; }

    public static CuentaDePac Crear(string proveedor, AmbienteDelPac ambiente) => new(proveedor, ambiente);

    /// <summary>De quién es el secreto, para <c>ICifradorDeSecretos</c>: copiado a otra cuenta no se puede abrir.</summary>
    public static string ContextoDelSecreto(Guid empresaId, Guid cuentaId) => $"pac:{empresaId}:{cuentaId}";

    /// <summary>Guarda credenciales nuevas y vuelve a timbrar con ellas, si estaba en pausa.</summary>
    public void CambiarAcceso(FormaDeAcceso acceso, string? usuario, SecretoCifrado secreto)
    {
        (Acceso, Usuario, Secreto) = (acceso, usuario, secreto);
        Reanudar();
    }

    /// <summary>Ya no se emite con ella. Sus credenciales se quedan mientras haya algo por timbrar.</summary>
    public void Desactivar() => Activa = false;

    /// <summary>Solo de una cuenta que ya no se usa: un secreto que no hace falta no se guarda.</summary>
    public void OlvidarCredenciales()
    {
        if (Activa)
        {
            throw new InvalidOperationException("La cuenta activa necesita sus credenciales.");
        }

        Secreto = null;
        Reanudar();
    }

    /// <summary>El PAC no va a timbrar nada de esta cuenta hasta que alguien la atienda.</summary>
    public void Pausar(string motivo, DateTimeOffset ahora)
    {
        MotivoDePausa = motivo.Length > LongitudMaximaDelMotivo ? motivo[..LongitudMaximaDelMotivo] : motivo;
        PausadaEn = ahora;
    }

    public void Reanudar() => (MotivoDePausa, PausadaEn) = (null, null);
}
