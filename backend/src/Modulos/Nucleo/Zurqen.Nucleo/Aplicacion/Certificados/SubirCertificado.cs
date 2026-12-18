using System.Security.Cryptography;
using System.Text;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.Cifrado;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Certificados;

namespace Zurqen.Nucleo.Aplicacion.Certificados;

/// <summary>
/// Sube o reemplaza el CSD (RF-NUC-07) o la e.firma (RF-NUC-08) de la empresa activa. No es un record: su
/// <c>ToString</c> escribiría la contraseña si alguien lo registrara (RNF-SEG-03).
/// </summary>
public sealed class SubirCertificado(
    TipoDeCertificado tipo, ReadOnlyMemory<byte> certificado, ReadOnlyMemory<byte> llave, string? contrasena)
{
    public TipoDeCertificado Tipo => tipo;

    public ReadOnlyMemory<byte> Certificado => certificado;

    public ReadOnlyMemory<byte> Llave => llave;

    public string? Contrasena => contrasena;
}

/// <summary>
/// Solo guarda un certificado que ya se comprobó: del SAT, del tipo pedido, del RFC de la empresa, vigente y con la llave
/// que le corresponde. El que estaba activo queda inactivo. Subir otra vez el mismo también lo reemplaza, que es como
/// se recupera si se pierde la llave maestra.
/// </summary>
public sealed class SubirCertificadoManejador(
    IEmpresaActual empresaActual,
    IEmpresasRepositorio empresas,
    ICertificadosRepositorio certificados,
    ICifradorDeSecretos cifrador,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj)
    : IManejador<SubirCertificado, CertificadoDto>
{
    public const string CampoDeContrasena = "contrasena";

    public const string SinContrasena = "Escribe la contraseña de la llave privada.";

    public async Task<Resultado<CertificadoDto>> ManejarAsync(SubirCertificado comando, CancellationToken ct)
    {
        var certificado = CertificadoDelSat.Leer(comando.Certificado.Span);
        var llave = LlavePrivadaCifrada.Leer(comando.Llave);
        var contrasena = string.IsNullOrEmpty(comando.Contrasena)
            ? ErrorDeValidacion.EnCampo(CampoDeContrasena, SinContrasena)
            : null;
        if (ErrorDeValidacion.Unir(certificado.Error, llave.Error, contrasena) is { } invalidos)
        {
            return invalidos;
        }

        await certificados.BloquearAsync(ct);
        var empresa = await empresas.ObtenerActivaAsync(empresaActual, ct);
        var leido = certificado.Valor;
        var ahora = reloj.GetUtcNow();
        if ((leido.RevisarPara(comando.Tipo, empresa.Rfc, ahora)
            ?? leido.RevisarLlave(llave.Valor, comando.Contrasena!)) is { } noSirve)
        {
            return noSirve;
        }

        var nuevo = Certificado.Crear(
            leido,
            cifrador.Cifrar(llave.Valor.Contenido, Certificado.ContextoDeLaLlave(empresa.Id, leido.Numero)),
            CifrarContrasena(comando.Contrasena!, Certificado.ContextoDeLaContrasena(empresa.Id, leido.Numero)));
        var anterior = await certificados.ObtenerActivoParaCambiarAsync(comando.Tipo, ct);
        anterior?.Reemplazar();
        certificados.Agregar(nuevo);

        bitacora.Registrar(
            Accion(comando.Tipo, esReemplazo: anterior is not null),
            AccionesDelNucleo.EntidadCertificado,
            nuevo.Id,
            CertificadoEnBitacora.De(anterior),
            CertificadoEnBitacora.De(nuevo));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : CertificadoDto.De(nuevo, empresa.Rfc, ahora);
    }

    private SecretoCifrado CifrarContrasena(string contrasena, string contexto)
    {
        var bytes = Encoding.UTF8.GetBytes(contrasena);
        try
        {
            return cifrador.Cifrar(bytes, contexto);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private static string Accion(TipoDeCertificado tipo, bool esReemplazo) => (tipo, esReemplazo) switch
    {
        (TipoDeCertificado.Csd, false) => AccionesDelNucleo.CsdRegistrado,
        (TipoDeCertificado.Csd, true) => AccionesDelNucleo.CsdReemplazado,
        (_, false) => AccionesDelNucleo.EFirmaRegistrada,
        _ => AccionesDelNucleo.EFirmaReemplazada,
    };
}
