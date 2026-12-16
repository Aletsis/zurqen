using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Zurqen.Nucleo.Aplicacion.SegundoFactor;
using Zurqen.Nucleo.Infraestructura.Autenticacion;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Infraestructura;

/// <summary>RF-NUC-02: códigos TOTP (RFC 6238) con un reloj falso.</summary>
public sealed class AutenticadorTotpTests
{
    /// <summary>Clave de los vectores de prueba de RFC 6238 (apéndice B) para SHA-1.</summary>
    private static readonly byte[] ClaveDelRfc = Encoding.ASCII.GetBytes("12345678901234567890");

    private readonly RelojFalso reloj = new(DateTimeOffset.FromUnixTimeSeconds(1_700_000_000));
    private readonly EphemeralDataProtectionProvider proteccion = new();

    private AutenticadorTotp Totp() => new(proteccion, reloj);

    /// <summary>Los 6 dígitos de la derecha de los vectores de 8 dígitos del RFC.</summary>
    [Theory]
    [InlineData(59L, "287082")]
    [InlineData(1111111109L, "081804")]
    [InlineData(1111111111L, "050471")]
    [InlineData(1234567890L, "005924")]
    [InlineData(2000000000L, "279037")]
    [InlineData(20000000000L, "353130")]
    public void Calcula_los_vectores_de_prueba_del_RFC_6238(long segundos, string esperado)
    {
        Assert.Equal(esperado, AutenticadorTotp.Calcular(ClaveDelRfc, segundos / AutenticadorTotp.SegundosPorPaso));
    }

    [Fact]
    public void La_clave_nueva_es_de_160_bits_y_se_guarda_cifrada()
    {
        var clave = Totp().NuevaClave();

        Assert.Matches("^[A-Z2-7]{32}$", clave.ParaLaApp);
        Assert.DoesNotContain(clave.ParaLaApp, clave.Cifrada);
        Assert.NotEqual(clave.ParaLaApp, Totp().NuevaClave().ParaLaApp);
    }

    [Fact]
    public void El_codigo_actual_es_valido_y_regresa_su_paso()
    {
        var totp = Totp();
        var clave = totp.NuevaClave();

        var paso = totp.Verificar(clave.Cifrada, CodigoDe(clave, totp.PasoActual()));

        Assert.Equal(1_700_000_000 / 30, paso);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void Acepta_el_paso_anterior_y_el_siguiente_por_la_diferencia_de_reloj(int desfase)
    {
        var totp = Totp();
        var clave = totp.NuevaClave();
        var paso = totp.PasoActual() + desfase;

        Assert.Equal(paso, totp.Verificar(clave.Cifrada, CodigoDe(clave, paso)));
    }

    [Fact]
    public void Un_codigo_vencido_no_es_valido()
    {
        var totp = Totp();
        var clave = totp.NuevaClave();
        var codigo = CodigoDe(clave, totp.PasoActual());

        reloj.Avanzar(TimeSpan.FromSeconds(2 * AutenticadorTotp.SegundosPorPaso));
        Assert.Null(totp.Verificar(clave.Cifrada, codigo));
    }

    [Fact]
    public void Un_codigo_de_otro_momento_o_de_otra_clave_no_es_valido()
    {
        var totp = Totp();
        var clave = totp.NuevaClave();

        Assert.Null(totp.Verificar(clave.Cifrada, CodigoDe(clave, totp.PasoActual() + 2)));
        Assert.Null(totp.Verificar(clave.Cifrada, CodigoDe(totp.NuevaClave(), totp.PasoActual())));
    }

    [Fact]
    public void El_paso_actual_cambia_cada_30_segundos()
    {
        var totp = Totp();
        reloj.Ahora = DateTimeOffset.FromUnixTimeSeconds(59);
        Assert.Equal(1, totp.PasoActual());
        reloj.Ahora = DateTimeOffset.FromUnixTimeSeconds(60);
        Assert.Equal(2, totp.PasoActual());
    }

    /// <summary>Vectores de RFC 4648, sección 10.</summary>
    [Theory]
    [InlineData("", "")]
    [InlineData("f", "MY")]
    [InlineData("fo", "MZXQ")]
    [InlineData("foo", "MZXW6")]
    [InlineData("foob", "MZXW6YQ")]
    [InlineData("fooba", "MZXW6YTB")]
    [InlineData("foobar", "MZXW6YTBOI")]
    public void Base32_codifica_los_vectores_del_RFC_4648(string texto, string esperado)
    {
        Assert.Equal(esperado, Base32.Codificar(Encoding.ASCII.GetBytes(texto)));
    }

    private static string CodigoDe(ClaveDeAutenticador clave, long paso) =>
        AutenticadorTotp.Calcular(Base32Prueba.Decodificar(clave.ParaLaApp), paso);
}

/// <summary>Los códigos de recuperación.</summary>
public sealed class CodigosDeRecuperacionTests
{
    private readonly CodigosDeRecuperacionAleatorios codigos = new();

    [Fact]
    public void Genera_10_codigos_distintos_de_10_caracteres_sin_caracteres_confusos()
    {
        var generados = codigos.Generar();

        Assert.Equal(10, generados.Count);
        Assert.Equal(10, generados.Distinct().Count());
        Assert.All(generados, c => Assert.Matches("^[a-km-np-z2-9]{5}-[a-km-np-z2-9]{5}$", c));
        Assert.All(generados, c => Assert.DoesNotMatch("[01ilo]", c));
    }

    [Fact]
    public void El_cifrado_es_SHA_256_e_ignora_mayusculas_espacios_y_guiones()
    {
        var cifrado = codigos.Cifrar("abcde-fghjk");

        Assert.Matches("^[0-9a-f]{64}$", cifrado);
        Assert.Equal(cifrado, codigos.Cifrar(" ABCDE FGHJK "));
        Assert.Equal(cifrado, codigos.Cifrar("abcdefghjk"));
        Assert.NotEqual(cifrado, codigos.Cifrar("abcde-fghjm"));
        Assert.DoesNotContain("abcde", cifrado);
    }

    [Fact]
    public void El_cifrado_coincide_con_SHA_256_del_codigo_limpio()
    {
        var esperado = Convert.ToHexStringLower(
            System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes("abcdefghjk")));

        Assert.Equal(esperado, codigos.Cifrar("ABCDE-FGHJK"));
    }
}

/// <summary>Lo que escribe la persona y la URI del QR.</summary>
public sealed class CodigoDeAutenticadorTests
{
    [Theory]
    [InlineData("123456", "123456")]
    [InlineData(" 123 456 ", "123456")]
    [InlineData("000001", "000001")]
    public void Acepta_6_digitos_con_espacios(string texto, string esperado)
    {
        Assert.Equal(esperado, CodigoDeAutenticador.Normalizar(texto));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12345a")]
    [InlineData("123-456")]
    [InlineData("١٢٣٤٥٦")]
    public void Rechaza_lo_que_no_son_6_digitos(string? texto)
    {
        Assert.Null(CodigoDeAutenticador.Normalizar(texto));
    }

    [Fact]
    public void La_uri_lleva_el_correo_la_clave_y_los_parametros_del_codigo()
    {
        Assert.Equal(
            "otpauth://totp/ZURQEN:ana%2Bmx%40empresa.mx?secret=ABC234&issuer=ZURQEN&algorithm=SHA1&digits=6&period=30",
            CodigoDeAutenticador.Uri("ana+mx@empresa.mx", "ABC234"));
    }
}
