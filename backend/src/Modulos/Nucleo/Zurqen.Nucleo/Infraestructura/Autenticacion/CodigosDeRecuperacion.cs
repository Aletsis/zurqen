using System.Security.Cryptography;
using System.Text;
using Zurqen.Nucleo.Aplicacion.SegundoFactor;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>
/// 10 códigos de recuperación de 10 caracteres al azar (<c>k7mpx-2qdab</c>), sin caracteres que se confundan.
/// Cada uno tiene unos 49 bits de azar y el bloqueo limita los intentos, así que basta con SHA-256 para guardarlos.
/// </summary>
public sealed class CodigosDeRecuperacionAleatorios : ICodigosDeRecuperacion
{
    public const int Cantidad = 10;

    public IReadOnlyList<string> Generar() => Enumerable.Range(0, Cantidad)
        .Select(_ => string.Join('-', RandomNumberGenerator.GetString(GeneradorDeContrasenas.Alfabeto, 10).Chunk(5)
            .Select(grupo => new string(grupo))))
        .ToList();

    public string Cifrar(string codigo)
    {
        var limpio = string.Concat(codigo.Where(c => !char.IsWhiteSpace(c) && c != '-')).ToLowerInvariant();
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(limpio)));
    }
}
