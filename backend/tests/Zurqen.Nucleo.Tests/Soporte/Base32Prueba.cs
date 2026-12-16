namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>Decodifica la clave Base32 como lo haría la app de autenticación del teléfono.</summary>
public static class Base32Prueba
{
    private const string Alfabeto = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static byte[] Decodificar(string texto)
    {
        var bytes = new List<byte>();
        int acumulado = 0, bits = 0;
        foreach (var c in texto.TrimEnd('='))
        {
            acumulado = (acumulado << 5) | Alfabeto.IndexOf(char.ToUpperInvariant(c));
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                bytes.Add((byte)(acumulado >> bits));
            }
        }

        return [.. bytes];
    }
}
