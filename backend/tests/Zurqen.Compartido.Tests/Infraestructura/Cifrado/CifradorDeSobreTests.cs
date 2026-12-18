using System.Security.Cryptography;
using System.Text;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura.Cifrado;

namespace Zurqen.Compartido.Tests.Infraestructura.Cifrado;

/// <summary>RNF-SEG-03 (S2, D5): lo cifrado solo se abre con su llave maestra y su contexto, y sin modificaciones.</summary>
public sealed class CifradorDeSobreTests : IDisposable
{
    private const string Contexto = "empresa:certificado:llave";
    private readonly DirectoryInfo _carpeta = Directory.CreateTempSubdirectory("zurqen-maestra-");
    private readonly byte[] _claro = Encoding.UTF8.GetBytes("la llave privada del CSD");

    public void Dispose() => _carpeta.Delete(recursive: true);

    private static string LlaveNueva() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private static CifradorDeSobre Cifrador() => new(LlavesMaestras.DeValor(LlaveNueva(), "prueba"));

    private void Guardar(int version) =>
        ArchivosDeLlave.Escribir(Path.Combine(_carpeta.FullName, $"{version}.llave"), LlaveNueva());

    private CifradorDeSobre ConLaCarpeta() => new(LlavesMaestras.DeCarpeta(_carpeta.FullName));

    [Fact]
    public void Lo_que_se_cifra_se_puede_descifrar()
    {
        var cifrador = Cifrador();

        var secreto = cifrador.Cifrar(_claro, Contexto);

        Assert.Equal(1, secreto.VersionDeLlave);
        Assert.Equal(1 + 60 + 28 + _claro.Length, secreto.Sobre.Length);
        Assert.Equal(_claro, cifrador.Descifrar(secreto, Contexto));
    }

    [Fact]
    public void Un_secreto_vacio_tambien_se_puede_guardar()
    {
        var cifrador = Cifrador();

        Assert.Empty(cifrador.Descifrar(cifrador.Cifrar([], Contexto), Contexto));
    }

    [Fact]
    public void Cifrar_dos_veces_lo_mismo_da_sobres_distintos_sin_el_texto_en_claro()
    {
        var cifrador = Cifrador();

        var uno = cifrador.Cifrar(_claro, Contexto).Sobre;
        var otro = cifrador.Cifrar(_claro, Contexto).Sobre;

        Assert.NotEqual(uno[1..], otro[1..]);
        Assert.Equal(-1, uno.AsSpan().IndexOf(_claro));
    }

    [Fact]
    public void Cada_secreto_tiene_su_llave_de_datos_y_sus_nonces_aleatorios()
    {
        var maestra = LlaveNueva();
        var cifrador = new CifradorDeSobre(LlavesMaestras.DeValor(maestra, "prueba"));
        var uno = cifrador.Cifrar(_claro, Contexto).Sobre;
        var otro = cifrador.Cifrar(_claro, Contexto).Sobre;

        var llaves = new[] { LlaveDeDatos(maestra, uno), LlaveDeDatos(maestra, otro) };
        var nonces = new[] { uno[1..13], uno[61..73], otro[1..13], otro[61..73] };

        Assert.Equal(3, llaves.Append(new byte[32]).Select(Convert.ToHexString).Distinct().Count());
        Assert.Equal(5, nonces.Append(new byte[12]).Select(Convert.ToHexString).Distinct().Count());
    }

    /// <summary>Abre con la llave maestra la primera parte del sobre: nonce (12), llave de datos (32) y etiqueta (16).</summary>
    private static byte[] LlaveDeDatos(string maestra, byte[] sobre)
    {
        using var aes = new AesGcm(Convert.FromBase64String(maestra), 16);
        var llave = new byte[32];
        aes.Decrypt(sobre[1..13], sobre[13..45], sobre[45..61], llave, Encoding.UTF8.GetBytes($"1|{Contexto}"));
        return llave;
    }

    [Fact]
    public void Con_otro_contexto_no_se_abre()
    {
        var cifrador = Cifrador();
        var secreto = cifrador.Cifrar(_claro, Contexto);

        Assert.ThrowsAny<CryptographicException>(() => cifrador.Descifrar(secreto, "otra-empresa:certificado:llave"));
    }

    [Fact]
    public void Con_otra_llave_maestra_no_se_abre()
    {
        var secreto = Cifrador().Cifrar(_claro, Contexto);

        Assert.ThrowsAny<CryptographicException>(() => Cifrador().Descifrar(secreto, Contexto));
    }

    [Fact]
    public void Un_sobre_modificado_en_cualquier_byte_no_se_abre()
    {
        var cifrador = Cifrador();
        var secreto = cifrador.Cifrar(_claro, Contexto);

        for (var i = 0; i < secreto.Sobre.Length; i++)
        {
            var alterado = secreto.Sobre.ToArray();
            alterado[i] ^= 1;
            Assert.ThrowsAny<CryptographicException>(
                () => cifrador.Descifrar(secreto with { Sobre = alterado }, Contexto));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(88)]
    public void Un_sobre_incompleto_no_tiene_un_formato_conocido(int bytes)
    {
        var sobre = new byte[bytes];
        if (bytes > 0)
        {
            sobre[0] = 1;
        }

        var error = Assert.Throws<CryptographicException>(
            () => Cifrador().Descifrar(new SecretoCifrado(1, sobre), Contexto));

        Assert.Equal("El secreto no tiene un formato conocido.", error.Message);
    }

    [Fact]
    public void Al_agregar_una_llave_maestra_lo_nuevo_usa_esa_y_lo_anterior_se_sigue_abriendo()
    {
        Guardar(1);
        var viejo = ConLaCarpeta().Cifrar(_claro, Contexto);
        Guardar(2);
        Guardar(10);
        var cifrador = ConLaCarpeta();

        var nuevo = cifrador.Cifrar(_claro, Contexto);

        Assert.Equal((1, 10), (viejo.VersionDeLlave, nuevo.VersionDeLlave));
        Assert.Equal(_claro, cifrador.Descifrar(viejo, Contexto));
        Assert.Equal(_claro, cifrador.Descifrar(nuevo, Contexto));
        Assert.ThrowsAny<CryptographicException>(
            () => cifrador.Descifrar(viejo with { VersionDeLlave = 2 }, Contexto));
    }
}

/// <summary>Archivos de llave maestra como los deja quien administra el servidor: solo para su dueño.</summary>
internal static class ArchivosDeLlave
{
    public static void Escribir(string ruta, string contenido, UnixFileMode modo = UnixFileMode.UserRead | UnixFileMode.UserWrite)
    {
        File.WriteAllText(ruta, contenido);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(ruta, modo);
        }
    }
}
