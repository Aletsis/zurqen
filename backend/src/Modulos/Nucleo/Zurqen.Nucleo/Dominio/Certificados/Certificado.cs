using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Certificados;

/// <summary>
/// El CSD o la e.firma que subió la empresa (RF-NUC-07, RF-NUC-08). Hay uno activo de cada tipo; al reemplazarlo, el
/// anterior se conserva inactivo para auditoría. La llave privada y su contraseña van cifradas (RNF-SEG-03) y no salen
/// del servidor.
/// </summary>
public sealed class Certificado : EntidadDeEmpresa
{
    private Certificado(
        TipoDeCertificado tipo,
        string numero,
        Rfc rfc,
        DateTimeOffset vigenteDesde,
        DateTimeOffset vigenteHasta,
        byte[] contenido)
    {
        Tipo = tipo;
        Numero = numero;
        Rfc = rfc;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
        Contenido = contenido;
    }

    public TipoDeCertificado Tipo { get; private set; }

    public string Numero { get; private set; }

    /// <summary>El de la empresa cuando se subió.</summary>
    public Rfc Rfc { get; private set; }

    public DateTimeOffset VigenteDesde { get; private set; }

    public DateTimeOffset VigenteHasta { get; private set; }

    /// <summary>El <c>.cer</c> en DER; es público y va en cada CFDI.</summary>
    public byte[] Contenido { get; private set; }

    /// <summary>El <c>.key</c> como lo entregó el SAT, cifrado otra vez con <see cref="ContextoDeLaLlave"/>.</summary>
    public SecretoCifrado LlavePrivada { get; private set; } = null!;

    /// <summary>La contraseña del <c>.key</c>, cifrada con <see cref="ContextoDeLaContrasena"/>.</summary>
    public SecretoCifrado Contrasena { get; private set; } = null!;

    public bool Activo { get; private set; } = true;

    public static Certificado Crear(CertificadoDelSat leido, SecretoCifrado llavePrivada, SecretoCifrado contrasena) =>
        new(leido.Tipo, leido.Numero, leido.Rfc, leido.VigenteDesde, leido.VigenteHasta, leido.Contenido)
        {
            LlavePrivada = llavePrivada,
            Contrasena = contrasena,
        };

    /// <summary>Otro certificado toma su lugar.</summary>
    public void Reemplazar() => Activo = false;

    /// <summary>Ata el secreto a su empresa y a su certificado: copiado a otra fila, no se abre.</summary>
    public static string ContextoDeLaLlave(Guid empresaId, string numero) => $"certificado:{empresaId}:{numero}:llave";

    public static string ContextoDeLaContrasena(Guid empresaId, string numero) =>
        $"certificado:{empresaId}:{numero}:contrasena";
}
