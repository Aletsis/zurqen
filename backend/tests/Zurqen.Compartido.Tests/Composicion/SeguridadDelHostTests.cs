using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;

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

    [Theory]
    [InlineData("Production", "Dedicada", ModoDeInstalacion.Dedicada)]
    [InlineData("Production", "Compartida", ModoDeInstalacion.Compartida)]
    [InlineData("Staging", " compartida ", ModoDeInstalacion.Compartida)]
    [InlineData("Development", "DEDICADA", ModoDeInstalacion.Dedicada)]
    [InlineData("Development", "Compartida", ModoDeInstalacion.Compartida)]
    public void El_modo_de_instalacion_se_lee_sin_importar_mayusculas(
        string entorno, string valor, ModoDeInstalacion esperado)
    {
        var (modo, problema) = SeguridadDelHost.LeerModoDeInstalacion(valor, Entorno(entorno));

        Assert.Equal(esperado, modo);
        Assert.Null(problema);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void En_desarrollo_sin_modo_de_instalacion_es_dedicada_como_la_V1(string? valor)
    {
        var (modo, problema) = SeguridadDelHost.LeerModoDeInstalacion(valor, Entorno("Development"));

        Assert.Equal(ModoDeInstalacion.Dedicada, modo);
        Assert.Null(problema);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Fuera_de_desarrollo_sin_modo_de_instalacion_no_arranca_y_lo_dice(string? valor)
    {
        var (modo, problema) = SeguridadDelHost.LeerModoDeInstalacion(valor, Entorno("Production"));

        Assert.Null(modo);
        Assert.Equal(
            "Falta Zurqen:Instalacion: el modo de instalación, Dedicada (un solo dueño y sus empresas) o Compartida "
            + "(SaaS). Defínelo en la configuración del servidor; ZURQEN nunca lo deduce de la petición.",
            problema);
    }

    [Theory]
    [InlineData("Production", "Local")]
    [InlineData("Development", "1")]
    [InlineData("Development", "Dedicada,Compartida")]
    [InlineData("Production", "SaaS")]
    public void Un_modo_de_instalacion_que_no_existe_no_sirve_en_ningun_entorno(string entorno, string valor)
    {
        var (modo, problema) = SeguridadDelHost.LeerModoDeInstalacion(valor, Entorno(entorno));

        Assert.Null(modo);
        Assert.Equal($"Zurqen:Instalacion vale \"{valor}\"; debe ser Dedicada o Compartida.", problema);
    }

    [Fact]
    public void ExigirModoDeInstalacion_detiene_el_arranque_con_el_motivo()
    {
        var builder = Builder("Production");

        var error = Assert.Throws<InvalidOperationException>(builder.ExigirModoDeInstalacion);

        Assert.StartsWith("Falta Zurqen:Instalacion:", error.Message);
    }

    [Fact]
    public void ExigirModoDeInstalacion_registra_el_modo_configurado()
    {
        var builder = Builder("Production", (SeguridadDelHost.ClaveModoDeInstalacion, "Compartida"));

        builder.ExigirModoDeInstalacion();
        using var host = builder.Build();

        Assert.Equal(ModoDeInstalacion.Compartida, host.Services.GetRequiredService<InstalacionConfigurada>().Modo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Fuera_de_desarrollo_sin_carpeta_de_archivos_no_arranca_y_lo_dice(string? carpeta)
    {
        var builder = carpeta is null
            ? Builder("Production")
            : Builder("Production", (SeguridadDelHost.ClaveCarpetaDeArchivos, carpeta));

        var error = Assert.Throws<InvalidOperationException>(builder.AgregarAlmacenDeArchivos);

        Assert.Equal(
            "Falta Zurqen:Archivos:Carpeta: la carpeta donde se guardan los archivos de las empresas, como el logotipo. "
            + "Defínela fuera del repositorio, legible solo por el usuario del servicio, la misma en la API y el Worker.",
            error.Message);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public void La_carpeta_de_archivos_es_una_ruta_absoluta(string entorno)
    {
        var builder = Builder(entorno, (SeguridadDelHost.ClaveCarpetaDeArchivos, "datos/archivos"));

        var error = Assert.Throws<InvalidOperationException>(builder.AgregarAlmacenDeArchivos);

        Assert.Equal("Zurqen:Archivos:Carpeta vale \"datos/archivos\"; debe ser una ruta absoluta.", error.Message);
    }

    [Fact]
    public void El_almacen_de_archivos_usa_la_carpeta_configurada()
    {
        var builder = Builder("Production", (SeguridadDelHost.ClaveCarpetaDeArchivos, _carpeta.FullName));

        builder.AgregarAlmacenDeArchivos();

        Assert.Equal(_carpeta.FullName, CarpetaRegistrada(builder));
        Assert.Contains(builder.Services, s => s.ServiceType == typeof(IAlmacenArchivos)
            && s.ImplementationType == typeof(AlmacenArchivosEnDisco) && s.Lifetime == ServiceLifetime.Scoped);
    }

    [Fact]
    public void En_desarrollo_sin_carpeta_los_archivos_van_a_los_datos_locales_del_usuario()
    {
        var builder = Builder("Development");

        builder.AgregarAlmacenDeArchivos();

        var carpeta = CarpetaRegistrada(builder);
        Assert.True(Path.IsPathFullyQualified(carpeta));
        Assert.EndsWith(Path.Combine("Zurqen", "archivos"), carpeta);
    }

    private static string CarpetaRegistrada(IHostApplicationBuilder builder) =>
        ((CarpetaDeArchivos)builder.Services.Single(s => s.ServiceType == typeof(CarpetaDeArchivos))
            .ImplementationInstance!).Ruta;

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
