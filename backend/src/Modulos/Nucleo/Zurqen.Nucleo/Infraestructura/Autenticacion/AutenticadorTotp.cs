using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Zurqen.Nucleo.Aplicacion.SegundoFactor;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>
/// TOTP de RFC 6238 con HMAC-SHA1, 6 dígitos y pasos de 30 segundos: lo que leen Google Authenticator, Microsoft
/// Authenticator y similares. La clave se guarda cifrada con Data Protection (S1, D9) y el reloj es inyectable para
/// probar códigos vencidos.
/// </summary>
public sealed class AutenticadorTotp(IDataProtectionProvider proteccion, TimeProvider reloj) : IAutenticadorTotp
{
    public const int SegundosPorPaso = 30;

    /// <summary>160 bits, el tamaño que recomienda RFC 4226 para HMAC-SHA1.</summary>
    public const int BytesDeClave = 20;

    /// <summary>Pasos aceptados antes y después del actual, por la diferencia de reloj del teléfono.</summary>
    public const int Tolerancia = 1;

    private readonly IDataProtector protector = proteccion.CreateProtector("Zurqen.Nucleo.SegundoFactor.v1");

    public ClaveDeAutenticador NuevaClave()
    {
        var clave = RandomNumberGenerator.GetBytes(BytesDeClave);
        return new ClaveDeAutenticador(Convert.ToBase64String(protector.Protect(clave)), Base32.Codificar(clave));
    }

    public long? Verificar(string claveCifrada, string codigo)
    {
        var clave = protector.Unprotect(Convert.FromBase64String(claveCifrada));
        var escrito = Encoding.ASCII.GetBytes(codigo);
        var actual = PasoActual();
        for (var paso = actual - Tolerancia; paso <= actual + Tolerancia; paso++)
        {
            if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Calcular(clave, paso)), escrito))
            {
                return paso;
            }
        }

        return null;
    }

    public long PasoActual() => reloj.GetUtcNow().ToUnixTimeSeconds() / SegundosPorPaso;

    /// <summary>El código de 6 dígitos de un paso (RFC 4226, sección 5.3: truncamiento dinámico).</summary>
    public static string Calcular(byte[] clave, long paso)
    {
        Span<byte> contador = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(contador, paso);
        Span<byte> hmac = stackalloc byte[HMACSHA1.HashSizeInBytes];
        HMACSHA1.HashData(clave, contador, hmac);
        var desplazamiento = hmac[^1] & 0x0F;
        var numero = BinaryPrimitives.ReadInt32BigEndian(hmac[desplazamiento..]) & 0x7FFFFFFF;
        return (numero % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }
}

/// <summary>Base32 de RFC 4648 sin relleno, el formato de la clave en una URI <c>otpauth://</c>.</summary>
public static class Base32
{
    public const string Alfabeto = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string Codificar(ReadOnlySpan<byte> datos)
    {
        var texto = new StringBuilder((datos.Length * 8 + 4) / 5);
        int acumulado = 0, bits = 0;
        foreach (var b in datos)
        {
            acumulado = (acumulado << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                texto.Append(Alfabeto[(acumulado >> bits) & 0x1F]);
            }
        }

        if (bits > 0)
        {
            texto.Append(Alfabeto[(acumulado << (5 - bits)) & 0x1F]);
        }

        return texto.ToString();
    }
}
