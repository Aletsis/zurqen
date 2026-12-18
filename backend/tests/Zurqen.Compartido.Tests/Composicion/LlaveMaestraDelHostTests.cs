using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Zurqen.Compartido.Aplicacion.Cifrado;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Tests.Infraestructura.Cifrado;

namespace Zurqen.Compartido.Tests.Composicion;

/// <summary>De dónde toma cada host la llave maestra (RNF-SEG-03; S2, D5).</summary>
public sealed class LlaveMaestraDelHostTests : IDisposable
{
    private const string Carpeta = LlaveMaestraDelHost.ClaveDeCarpeta;
    private const string Valor = LlaveMaestraDelHost.ClaveDeValor;
    private readonly DirectoryInfo _carpeta = Directory.CreateTempSubdirectory("zurqen-maestra-");
    private readonly string _llave = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public LlaveMaestraDelHostTests() =>
        ArchivosDeLlave.Escribir(Path.Combine(_carpeta.FullName, "7.llave"), _llave);

    public void Dispose() => _carpeta.Delete(recursive: true);

    private static HostApplicationBuilder Builder(string entorno, params (string Clave, string Valor)[] valores)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = entorno });
        builder.Configuration.AddInMemoryCollection(valores.Select(v => KeyValuePair.Create(v.Clave, (string?)v.Valor)));
        return builder;
    }

    private static T Servicio<T>(HostApplicationBuilder builder) where T : notnull
    {
        builder.AgregarLlaveMaestra();
        return builder.Build().Services.GetRequiredService<T>();
    }

    private static string ErrorAlAgregar(HostApplicationBuilder builder) =>
        Assert.Throws<InvalidOperationException>(builder.AgregarLlaveMaestra).Message;

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public void La_carpeta_configurada_sirve_en_cualquier_entorno(string entorno)
    {
        var builder = Builder(entorno, (Carpeta, _carpeta.FullName));

        Assert.Equal(7, Servicio<IProveedorLlaves>(builder).VersionActual);
    }

    [Fact]
    public void El_cifrador_usa_la_llave_configurada()
    {
        var cifrador = Servicio<ICifradorDeSecretos>(Builder("Production", (Carpeta, _carpeta.FullName)));

        var secreto = cifrador.Cifrar([1, 2, 3], "prueba");

        Assert.Equal(7, secreto.VersionDeLlave);
        Assert.Equal([1, 2, 3], cifrador.Descifrar(secreto, "prueba"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void Fuera_de_desarrollo_sin_carpeta_no_arranca_y_lo_dice(string? carpeta)
    {
        var builder = carpeta is null ? Builder("Production") : Builder("Production", (Carpeta, carpeta));

        Assert.Equal(
            "Falta Zurqen:LlaveMaestra:Carpeta: la carpeta con la llave maestra que cifra el CSD y la e.firma. Defínela "
            + "fuera del repositorio, legible solo por el usuario del servicio, la misma en la API y el Worker.",
            ErrorAlAgregar(builder));
    }

    [Fact]
    public void Fuera_de_desarrollo_la_llave_no_puede_ir_en_la_configuracion()
    {
        var error = ErrorAlAgregar(Builder("Staging", (Carpeta, _carpeta.FullName), (Valor, _llave)));

        Assert.Equal(
            "Zurqen:LlaveMaestra:Valor solo se usa en desarrollo: la configuración queda a la vista de más personas que "
            + "un archivo. Guarda la llave maestra en la carpeta de Zurqen:LlaveMaestra:Carpeta.",
            error);
        Assert.DoesNotContain(_llave, error);
    }

    [Fact]
    public void Fuera_de_desarrollo_una_carpeta_que_no_sirve_detiene_el_arranque()
    {
        Assert.Equal(
            "Zurqen:LlaveMaestra:Carpeta vale \"datos/llaves\"; debe ser una ruta absoluta.",
            ErrorAlAgregar(Builder("Production", (Carpeta, "datos/llaves"))));
        Assert.StartsWith(
            "No existe la carpeta", ErrorAlAgregar(Builder("Production", (Carpeta, _carpeta.FullName + "-otra"))));
    }

    [Fact]
    public void En_desarrollo_la_llave_puede_venir_de_user_secrets() =>
        Assert.Equal(1, Servicio<IProveedorLlaves>(Builder("Development", (Valor, _llave))).VersionActual);

    [Fact]
    public void En_desarrollo_sin_llave_arranca_y_lo_dice_al_usarla()
    {
        var builder = Builder("Development");
        builder.AgregarLlaveMaestra();
        using var host = builder.Build();

        Assert.Equal(
            "Falta Zurqen:LlaveMaestra:Valor. En desarrollo, defínela con dotnet user-secrets (ver README).",
            Assert.Throws<InvalidOperationException>(host.Services.GetRequiredService<IProveedorLlaves>).Message);
    }
}
