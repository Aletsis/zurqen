using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Zurqen.Comercial;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.Cifrado;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Facturacion;
using Zurqen.Fiscal;
using Zurqen.Nucleo;
using Zurqen.Nucleo.Infraestructura.Datos;
using Zurqen.Nucleo.Infraestructura.Instalacion;
using Zurqen.Nucleo.Infraestructura.Tareas;

namespace Zurqen.Worker.Tests;

public sealed class HostDelWorkerTests
{
    private static readonly string Cadena =
        Environment.GetEnvironmentVariable("ZURQEN_TEST_CS")
        ?? "Host=localhost;Database=zurqen_test;Username=zurqen_app;Password=zurqen_app_dev";

    /// <summary>zurqen_test es de todas las pruebas: un Worker de verdad movería las facturas de las demás.</summary>
    private const string SinTareas = "--Zurqen:Tareas:Activas=false";

    [Theory]
    [InlineData(new string[0], true)]
    [InlineData(new[] { SinTareas }, false)]
    public void Ejecuta_las_tareas_de_los_modulos_salvo_que_se_apaguen(string[] args, bool activas)
    {
        using var host = HostDelWorker.Construir(["--environment", "Development", .. args]);

        Assert.Equal(activas, host.Services.GetServices<IHostedService>().OfType<EjecutorDeTareas>().Any());
    }

    private static NucleoDbContext Contexto()
    {
        var builder = new DbContextOptionsBuilder<NucleoDbContext>();
        builder.UsarZurqen(Cadena, new EmpresaActual(), NucleoDbContext.Esquema);
        return new NucleoDbContext(builder.Options);
    }

    [Fact]
    public async Task Sin_comando_no_arranca_si_la_base_se_instalo_con_otro_modo()
    {
        // zurqen_test queda fijada como dedicada, como la dejan todos los hosts de las pruebas.
        await using (var db = Contexto())
        {
            await new InstalacionRepositorioEf(db)
                .FijarSiFaltaAsync(ModoDeInstalacion.Dedicada, DateTimeOffset.UtcNow, default);
        }

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => HostDelWorker.EjecutarAsync(
            [
                "--environment", "Development", $"--ConnectionStrings:Zurqen={Cadena}",
                "--Zurqen:Instalacion=Compartida",
            ],
            TextWriter.Null, TextWriter.Null, default));

        Assert.StartsWith(
            "La base de datos se instaló como Dedicada y Zurqen:Instalacion dice Compartida.", error.Message);
    }

    [Theory]
    [InlineData(new string[0], null)]
    [InlineData(new[] { "crear-empresa-inicial" }, "crear-empresa-inicial")]
    [InlineData(new[] { "--environment", "Development" }, null)]
    [InlineData(new[] { "--environment", "Development", "restablecer-contrasena" }, "restablecer-contrasena")]
    [InlineData(new[] { "--ConnectionStrings:Zurqen=Host=x", "crear-empresa-inicial" }, "crear-empresa-inicial")]
    [InlineData(new[] { "/environment", "Production", "crear-empresa-inicial", "otro" }, "crear-empresa-inicial")]
    public void El_comando_es_el_primer_argumento_que_no_es_configuracion(string[] args, string? comando)
    {
        Assert.Equal(comando, HostDelWorker.Comando(args));
    }

    [Fact]
    public void Compone_los_mismos_modulos_que_la_API()
    {
        Assert.Collection(
            HostDelWorker.Modulos(),
            m => Assert.IsType<ModuloNucleo>(m),
            m => Assert.IsType<ModuloFiscal>(m),
            m => Assert.IsType<ModuloComercial>(m),
            m => Assert.IsType<ModuloFacturacion>(m));
    }

    [Fact]
    public void En_desarrollo_el_host_valida_que_todos_los_servicios_se_puedan_construir()
    {
        using var host = HostDelWorker.Construir(["--environment", "Development"]);

        Assert.Equal(Environments.Development, host.Services.GetRequiredService<IHostEnvironment>().EnvironmentName);
        Assert.NotNull(host.Services.GetRequiredService<IServiceScopeFactory>().CreateScope()
            .ServiceProvider.GetRequiredService<IEmpresaActual>());
    }

    [Theory]
    [InlineData("postgres")]
    [InlineData("zurqen_owner")]
    public void Fuera_de_desarrollo_no_arranca_con_un_rol_que_se_salta_el_RLS(string rol)
    {
        var error = Assert.Throws<InvalidOperationException>(() => HostDelWorker.Construir(
            ["--environment", "Production", $"--ConnectionStrings:Zurqen=Host=db;Username={rol}"]));

        Assert.StartsWith($"La cadena de conexión ConnectionStrings:Zurqen usa el rol {rol};", error.Message);
    }

    [Fact]
    public void Fuera_de_desarrollo_arranca_con_zurqen_app()
    {
        var maestra = Directory.CreateTempSubdirectory("zurqen-maestra-");
        try
        {
            var archivo = Path.Combine(maestra.FullName, "1.llave");
            File.WriteAllText(archivo, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(archivo, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }

            using var host = HostDelWorker.Construir(
                [.. ArgumentosDeProduccion, $"--Zurqen:LlaveMaestra:Carpeta={maestra.FullName}"]);

            Assert.Equal(Environments.Production, host.Services.GetRequiredService<IHostEnvironment>().EnvironmentName);
            Assert.Equal(ModoDeInstalacion.Compartida, host.Services.GetRequiredService<InstalacionConfigurada>().Modo);
            Assert.Equal(1, host.Services.GetRequiredService<IProveedorLlaves>().VersionActual);
        }
        finally
        {
            maestra.Delete(recursive: true);
        }
    }

    /// <summary>Todo lo que pide el arranque, menos la llave maestra.</summary>
    private static string[] ArgumentosDeProduccion =>
        ["--environment", "Production", "--ConnectionStrings:Zurqen=Host=db;Username=zurqen_app",
            "--Zurqen:Instalacion=Compartida", $"--Zurqen:Archivos:Carpeta={Path.GetTempPath()}"];

    [Fact]
    public void Fuera_de_desarrollo_no_arranca_sin_llave_maestra()
    {
        var error = Assert.Throws<InvalidOperationException>(() => HostDelWorker.Construir(ArgumentosDeProduccion));

        Assert.StartsWith("Falta Zurqen:LlaveMaestra:Carpeta:", error.Message);
    }

    [Theory]
    [InlineData("Production", null, "Falta Zurqen:Instalacion:")]
    [InlineData("Development", "Local", "Zurqen:Instalacion vale \"Local\";")]
    public void No_arranca_sin_un_modo_de_instalacion_valido_y_lo_dice(string entorno, string? modo, string motivo)
    {
        string[] args = ["--environment", entorno, "--ConnectionStrings:Zurqen=Host=db;Username=zurqen_app"];
        if (modo is not null)
        {
            args = [.. args, $"--Zurqen:Instalacion={modo}"];
        }

        var error = Assert.Throws<InvalidOperationException>(() => HostDelWorker.Construir(args));

        Assert.StartsWith(motivo, error.Message);
    }

    [Fact]
    public void Fuera_de_desarrollo_no_arranca_sin_carpeta_de_archivos()
    {
        var error = Assert.Throws<InvalidOperationException>(() => HostDelWorker.Construir(
            ["--environment", "Production", "--ConnectionStrings:Zurqen=Host=db;Username=zurqen_app",
                "--Zurqen:Instalacion=Compartida"]));

        Assert.StartsWith("Falta Zurqen:Archivos:Carpeta:", error.Message);
    }

    [Fact]
    public async Task Un_comando_desconocido_termina_con_codigo_1_y_lo_explica()
    {
        var errores = new StringWriter();

        var codigo = await HostDelWorker.EjecutarAsync(
            ["--environment", "Development", "foo"], TextWriter.Null, errores, default);

        Assert.Equal(1, codigo);
        var lineas = errores.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("Comando desconocido: foo. Comandos disponibles:", lineas[0]);
        Assert.Equal(
            "  cambiar-modo-de-instalacion: Cambia el modo con que se instaló ZURQEN: Dedicada (un solo dueño y sus "
            + "empresas) o Compartida (SaaS). Después cambia Zurqen:Instalacion en la API y el Worker. Argumento: --modo.",
            lineas[1]);
        Assert.StartsWith("  crear-empresa-inicial: Da de alta una empresa", lineas[2]);
        Assert.StartsWith("  importar-catalogos: Importa los catálogos del SAT", lineas[3]);
        Assert.StartsWith("  restablecer-contrasena: Genera una contraseña temporal", lineas[4]);
        Assert.StartsWith("  restablecer-segundo-factor: Quita el segundo factor de la persona", lineas[5]);
        Assert.Equal(6, lineas.Length);
    }

    [Fact]
    public async Task Si_lo_detienen_mientras_arranca_termina_con_codigo_0()
    {
        var errores = new StringWriter();
        using var detener = new CancellationTokenSource();
        await detener.CancelAsync();

        var codigo = await HostDelWorker.EjecutarAsync(
            ["--environment", "Development", $"--ConnectionStrings:Zurqen={Cadena}", SinTareas], TextWriter.Null, errores,
            detener.Token);

        Assert.Equal(0, codigo);
        Assert.Empty(errores.ToString());
    }

    [Fact]
    public async Task Sin_comando_corre_hasta_que_se_detiene_y_termina_con_codigo_0()
    {
        var errores = new StringWriter();
        // Con margen para que el candado del modo de instalación se conecte a la base al arrancar.
        var espera = TimeSpan.FromSeconds(2);
        using var detener = new CancellationTokenSource(espera);
        var reloj = System.Diagnostics.Stopwatch.StartNew();

        var codigo = await HostDelWorker.EjecutarAsync(
            ["--environment", "Development", $"--ConnectionStrings:Zurqen={Cadena}", SinTareas], TextWriter.Null, errores,
            detener.Token);

        Assert.Equal(0, codigo);
        Assert.Empty(errores.ToString());
        Assert.True(reloj.Elapsed >= espera * 0.9, $"El host terminó en {reloj.Elapsed} sin esperar a que lo detuvieran.");
    }
}
