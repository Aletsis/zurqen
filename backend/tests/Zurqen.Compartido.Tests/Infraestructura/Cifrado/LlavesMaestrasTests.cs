using Zurqen.Compartido.Infraestructura.Cifrado;

namespace Zurqen.Compartido.Tests.Infraestructura.Cifrado;

/// <summary>La llave maestra del servidor (RNF-SEG-03; S2, D5): si algo está mal, se dice al arrancar.</summary>
public sealed class LlavesMaestrasTests : IDisposable
{
    private static readonly byte[] Llave = [.. Enumerable.Range(0, 32).Select(i => (byte)i)];
    private readonly DirectoryInfo _carpeta = Directory.CreateTempSubdirectory("zurqen-maestra-");

    public void Dispose() => _carpeta.Delete(recursive: true);

    private string Archivo(string nombre) => Path.Combine(_carpeta.FullName, nombre);

    private string ErrorDeLaCarpeta() =>
        Assert.Throws<InvalidOperationException>(() => LlavesMaestras.DeCarpeta(_carpeta.FullName)).Message;

    [Fact]
    public void Lee_una_llave_por_archivo_e_ignora_los_demas()
    {
        ArchivosDeLlave.Escribir(Archivo("3.llave"), Convert.ToBase64String(Llave) + "\n");
        File.WriteAllText(Archivo("notas.txt"), "x");

        var llaves = LlavesMaestras.DeCarpeta(_carpeta.FullName);

        Assert.Equal(3, llaves.VersionActual);
        Assert.Equal(Llave, llaves.Obtener(3).ToArray());
        Assert.Equal(
            "Falta la versión 1 de la llave maestra: hay secretos cifrados con ella.",
            Assert.Throws<InvalidOperationException>(() => llaves.Obtener(1)).Message);
    }

    [Fact]
    public void Un_valor_es_la_version_1()
    {
        var llaves = LlavesMaestras.DeValor(Convert.ToBase64String(Llave), "prueba");

        Assert.Equal(1, llaves.VersionActual);
        Assert.Equal(Llave, llaves.Obtener(1).ToArray());
    }

    [Theory]
    [InlineData("no es base64")]
    [InlineData("")]
    [InlineData("AAECAwQFBgcICQoLDA0ODw==")]
    [InlineData("AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8gIQ==")]
    public void Lo_que_no_son_32_bytes_en_base64_no_sirve_y_no_se_muestra(string valor)
    {
        var error = Assert.Throws<InvalidOperationException>(() => LlavesMaestras.DeValor(valor, "La prueba"));

        Assert.Equal(
            "La prueba no es una llave maestra: deben ser 32 bytes aleatorios en base64 (openssl rand -base64 32).",
            error.Message);
    }

    [Fact]
    public void Sin_carpeta_o_sin_llaves_lo_dice()
    {
        var noExiste = Archivo("no-existe");

        Assert.Equal($"No hay ninguna llave maestra en {_carpeta.FullName}; falta 1.llave.", ErrorDeLaCarpeta());
        Assert.Equal(
            $"No existe la carpeta de la llave maestra: {noExiste}.",
            Assert.Throws<InvalidOperationException>(() => LlavesMaestras.DeCarpeta(noExiste)).Message);
    }

    [Theory]
    [InlineData("actual.llave")]
    [InlineData("0.llave")]
    [InlineData("-1.llave")]
    public void El_nombre_del_archivo_es_la_version(string nombre)
    {
        ArchivosDeLlave.Escribir(Archivo(nombre), Convert.ToBase64String(Llave));

        Assert.Equal(
            $"{Archivo(nombre)} no tiene un nombre válido: el de una llave maestra es su versión, por ejemplo 1.llave.",
            ErrorDeLaCarpeta());
    }

    [Fact]
    public void Dos_archivos_de_la_misma_version_no_sirven()
    {
        ArchivosDeLlave.Escribir(Archivo("1.llave"), Convert.ToBase64String(Llave));
        ArchivosDeLlave.Escribir(Archivo("01.llave"), Convert.ToBase64String(Llave));

        Assert.Contains("no tiene un nombre válido", ErrorDeLaCarpeta());
    }

    [Theory]
    [InlineData(UnixFileMode.GroupRead)]
    [InlineData(UnixFileMode.OtherRead)]
    [InlineData(UnixFileMode.OtherWrite)]
    public void Un_archivo_al_que_llegan_otros_usuarios_no_sirve(UnixFileMode deOtros)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        ArchivosDeLlave.Escribir(Archivo("1.llave"), Convert.ToBase64String(Llave), UnixFileMode.UserRead | deOtros);

        Assert.Equal(
            $"Otros usuarios del servidor tienen acceso a {Archivo("1.llave")}; déjalo solo para el usuario del "
            + "servicio (chmod 600).",
            ErrorDeLaCarpeta());
    }
}
