using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Zurqen.Compartido.Composicion;

namespace Zurqen.Compartido.Tests.Composicion;

/// <summary>Secretos y llaves fuera del repositorio, y la aplicación nunca con un rol dueño del RLS (S1 · PR 2, D9).</summary>
public sealed class SeguridadDelHostTests : IDisposable
{
    private readonly DirectoryInfo _carpeta = Directory.CreateTempSubdirectory("zurqen-llaves-");

    public void Dispose() => _carpeta.Delete(recursive: true);

    private static HostApplicationBuilder Builder(string entorno, params (string Clave, string Valor)[] valores)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = entorno });
        builder.Configuration.AddInMemoryCollection(valores.Select(v => KeyValuePair.Create(v.Clave, (string?)v.Valor)));
        return builder;
    }

    private static IHostEnvironment Entorno(string nombre) =>
        Builder(nombre).Environment;

    [Theory]
    [InlineData("Username=postgres", "postgres")]
    [InlineData("Host=db;Username=zurqen_owner;Password=x", "zurqen_owner")]
    [InlineData("Host=db;User ID=POSTGRES", "POSTGRES")]
    [InlineData("Host=db;Username=Zurqen_Owner", "Zurqen_Owner")]
    public void Fuera_de_desarrollo_un_rol_dueno_o_superusuario_no_puede_arrancar(string cadena, string rol)
    {
        var problema = SeguridadDelHost.ProblemaConLaCadenaDeConexion(cadena, Entorno("Production"));

        Assert.Equal(
            $"La cadena de conexión ConnectionStrings:Zurqen usa el rol {rol}; fuera de desarrollo ZURQEN solo se "
            + "conecta con zurqen_app, que no puede saltarse el aislamiento entre empresas (RLS).",
            problema);
    }

    [Theory]
    [InlineData("Host=db;Database=zurqen")]
    [InlineData("Host=db;Username= ")]
    public void Fuera_de_desarrollo_la_cadena_debe_decir_el_usuario(string cadena)
    {
        var problema = SeguridadDelHost.ProblemaConLaCadenaDeConexion(cadena, Entorno("Staging"));

        Assert.Equal(
            "La cadena de conexión ConnectionStrings:Zurqen no indica el usuario (Username); "
            + "fuera de desarrollo debe ser zurqen_app.",
            problema);
    }

    [Theory]
    [InlineData("Production", "Host=db;Username=zurqen_app;Password=x")]
    [InlineData("Production", "Host=db;Username=postgres_lector")]
    [InlineData("Production", null)]
    [InlineData("Production", " ")]
    [InlineData("Development", "Username=postgres")]
    [InlineData("Development", "Username=zurqen_owner")]
    [InlineData("Development", "Host=db")]
    public void Se_acepta_zurqen_app_la_falta_de_cadena_y_cualquier_rol_en_desarrollo(string entorno, string? cadena)
    {
        Assert.Null(SeguridadDelHost.ProblemaConLaCadenaDeConexion(cadena, Entorno(entorno)));
    }

    [Fact]
    public void ExigirRolDeAplicacion_detiene_el_arranque_con_el_motivo()
    {
        var builder = Builder("Production", ("ConnectionStrings:Zurqen", "Host=db;Username=zurqen_owner"));

        var error = Assert.Throws<InvalidOperationException>(builder.ExigirRolDeAplicacion);

        Assert.StartsWith("La cadena de conexión ConnectionStrings:Zurqen usa el rol zurqen_owner;", error.Message);
    }

    [Fact]
    public void ExigirRolDeAplicacion_deja_arrancar_con_zurqen_app()
    {
        var builder = Builder("Production", ("ConnectionStrings:Zurqen", "Host=db;Username=zurqen_app"));

        builder.ExigirRolDeAplicacion();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Fuera_de_desarrollo_sin_carpeta_de_llaves_no_arranca_y_lo_dice(string? carpeta)
    {
        var builder = carpeta is null
            ? Builder("Production")
            : Builder("Production", (SeguridadDelHost.ClaveCarpetaDeLlaves, carpeta));

        var error = Assert.Throws<InvalidOperationException>(builder.AgregarLlavesDeProteccion);

        Assert.Equal(
            "Falta Zurqen:Llaves:Carpeta: la carpeta donde se guardan las llaves que cifran las sesiones. "
            + "Defínela fuera del repositorio, legible solo por el usuario del servicio.",
            error.Message);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public void Las_llaves_se_guardan_en_la_carpeta_configurada_y_sobreviven_al_reinicio(string entorno)
    {
        var cifrado = Proteger(entorno, "sesión");

        Assert.Single(_carpeta.GetFiles("key-*.xml"));
        // Otro proceso con la misma carpeta (un reinicio) descifra lo que cifró el anterior.
        Assert.Equal("sesión", Proveedor(entorno).CreateProtector("pruebas").Unprotect(cifrado));
    }

    [Fact]
    public void En_desarrollo_sin_carpeta_usa_la_predeterminada_con_el_mismo_nombre_de_aplicacion()
    {
        var builder = Builder("Development");
        builder.AgregarLlavesDeProteccion();
        using var host = builder.Build();

        var opciones = host.Services.GetRequiredService<IOptions<DataProtectionOptions>>().Value;

        Assert.Equal("Zurqen", opciones.ApplicationDiscriminator);
        Assert.Empty(_carpeta.GetFiles());
    }

    private string Proteger(string entorno, string texto) =>
        Proveedor(entorno).CreateProtector("pruebas").Protect(texto);

    private IDataProtectionProvider Proveedor(string entorno)
    {
        var builder = Builder(entorno, (SeguridadDelHost.ClaveCarpetaDeLlaves, _carpeta.FullName));
        builder.AgregarLlavesDeProteccion();
        var host = builder.Build();
        Assert.Equal(
            "Zurqen",
            host.Services.GetRequiredService<IOptions<DataProtectionOptions>>().Value.ApplicationDiscriminator);
        return host.Services.GetRequiredService<IDataProtectionProvider>();
    }
}
