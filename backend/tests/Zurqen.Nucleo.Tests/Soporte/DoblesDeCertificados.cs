using System.Text;
using Zurqen.Compartido.Aplicacion.Cifrado;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Certificados;
using Zurqen.Nucleo.Dominio.Certificados;

namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>Certificados en memoria; recuerda si se bloqueó la empresa antes de leer el activo.</summary>
internal sealed class CertificadosEnMemoria : ICertificadosRepositorio
{
    public List<Certificado> Guardados { get; } = [];

    public bool Bloqueados { get; private set; }

    public bool LeidoConBloqueo { get; private set; }

    public Task<IReadOnlyList<Certificado>> ListarActivosAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Certificado>>(Guardados.Where(c => c.Activo).ToList());

    public Task<Certificado?> ObtenerActivoParaCambiarAsync(TipoDeCertificado tipo, CancellationToken ct)
    {
        LeidoConBloqueo = Bloqueados;
        return Task.FromResult(Guardados.SingleOrDefault(c => c.Activo && c.Tipo == tipo));
    }

    public Task BloquearAsync(CancellationToken ct)
    {
        Bloqueados = true;
        return Task.CompletedTask;
    }

    public void Agregar(Certificado certificado) => Guardados.Add(certificado);
}

/// <summary>No cifra: deja a la vista el contexto y el contenido para revisarlos.</summary>
internal sealed class CifradorFalso : ICifradorDeSecretos
{
    public SecretoCifrado Cifrar(ReadOnlySpan<byte> claro, string contexto) =>
        new(1, [.. Encoding.UTF8.GetBytes(contexto + "="), .. claro]);

    /// <summary>Los mismos arreglos que entregó, para ver si quien los pidió los borró.</summary>
    public List<byte[]> Entregados { get; } = [];

    public byte[] Descifrar(SecretoCifrado secreto, string contexto)
    {
        var claro = secreto.Sobre[(Encoding.UTF8.GetByteCount(contexto) + 1)..];
        Entregados.Add(claro);
        return claro;
    }
}
