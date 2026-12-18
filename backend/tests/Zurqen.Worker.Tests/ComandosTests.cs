using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Instalacion;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Infraestructura.Datos;
using Zurqen.Nucleo.Infraestructura.Instalacion;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Worker.Tests;

/// <summary>S1 D10: comandos de consola del Worker contra zurqen_test con el rol de la app.</summary>
public sealed class ComandosTests
{
    private static readonly string Cadena =
        Environment.GetEnvironmentVariable("ZURQEN_TEST_CS")
        ?? "Host=localhost;Database=zurqen_test;Username=zurqen_app;Password=zurqen_app_dev";

    private static async Task<(int Codigo, string Salida, string Errores)> Ejecutar(params string[] argumentos)
    {
        var salida = new StringWriter();
        var errores = new StringWriter();
        string[] args = ["--environment", "Development", $"--ConnectionStrings:Zurqen={Cadena}", .. argumentos];
        var codigo = await HostDelWorker.EjecutarAsync(args, salida, errores, default);
        return (codigo, salida.ToString(), errores.ToString());
    }

    private static NucleoDbContext Contexto(Guid? empresaId, Guid? usuarioId)
    {
        var empresa = new EmpresaActual();
        var usuario = new UsuarioActual();
        if (empresaId is { } e)
        {
            empresa.Establecer(e);
        }

        if (usuarioId is { } u)
        {
            usuario.Establecer(u);
        }

        var builder = new DbContextOptionsBuilder<NucleoDbContext>();
        builder.UsarZurqen(Cadena, empresa, NucleoDbContext.Esquema, usuario);
        return new NucleoDbContext(builder.Options);
    }

    /// <summary>Los registros de bitácora de la empresa de la persona con ese correo, del más antiguo al más reciente.</summary>
    private static async Task<List<RegistroDeBitacora>> BitacoraDe(string correo)
    {
        Guid usuarioId, empresaId;
        await using (var db = Contexto(null, null))
        {
            usuarioId = (await db.Database
                .SqlQuery<Guid>($"SELECT id AS \"Value\" FROM nucleo.buscar_usuario_para_inicio_de_sesion({correo})")
                .ToListAsync()).Single();
        }

        await using (var db = Contexto(null, usuarioId))
        {
            empresaId = (await db.Membresias.SingleAsync()).EmpresaId;
        }

        await using var deLaEmpresa = Contexto(empresaId, null);
        return await deLaEmpresa.Bitacora.OrderBy(r => r.Id).ToListAsync();
    }

    private static string[] Lineas(string texto) => texto.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    private static Task<(int Codigo, string Salida, string Errores)> CrearEmpresa(
        string correo, params string[] mas) => Ejecutar(
    [
        "crear-empresa-inicial",
        "--rfc", RfcDePrueba.Moral(),
        "--razon-social", "EMPRESA DEL WORKER",
        "--regimen-fiscal", "601",
        "--codigo-postal", "64000",
        "--correo", correo,
        "--nombre", "Dirección",
        "--apellido-paterno", "del Worker",
        .. mas,
    ]);

    [Fact]
    public async Task Crear_empresa_inicial_imprime_la_contrasena_temporal()
    {
        var correo = $"worker-{Guid.NewGuid():N}@prueba.mx";

        var (codigo, salida, errores) = await CrearEmpresa(correo);

        Assert.Equal(0, codigo);
        Assert.Empty(errores);
        var lineas = Lineas(salida);
        Assert.Matches("^Empresa creada: [0-9a-f-]{36}$", lineas[0]);
        Assert.Equal($"Persona de Dirección: {correo}", lineas[1]);
        Assert.Matches("^Contraseña temporal: [a-z2-9]{4}(-[a-z2-9]{4}){3}$", lineas[2]);
        Assert.Equal("Entrégala por un medio seguro; ZURQEN pedirá cambiarla al entrar.", lineas[3]);
    }

    [Fact]
    public async Task RF_NUC_13_crear_empresa_inicial_activa_los_modulos_que_se_le_indican()
    {
        var correo = $"worker-{Guid.NewGuid():N}@prueba.mx";

        var (codigo, _, errores) = await CrearEmpresa(correo, "--modulos", "comercial");
        var (codigoConError, _, erroresDeModulo) = await CrearEmpresa(correo, "--modulos", "tienda");

        Assert.Equal((0, string.Empty), (codigo, errores));
        var creada = (await BitacoraDe(correo)).Single(r => r.Accion == "empresa.creada");
        await using var db = Contexto(creada.EmpresaId, null);
        var modulo = await db.ModulosDeEmpresa.SingleAsync();
        Assert.Equal(("comercial", true), (modulo.Clave, modulo.Activo));
        Assert.Equal(1, codigoConError);
        Assert.Contains("  --modulos: No existe el módulo tienda.", Lineas(erroresDeModulo));
    }

    [Fact]
    public async Task Crear_empresa_inicial_con_datos_invalidos_los_lista_como_argumentos()
    {
        var (codigo, salida, errores) = await Ejecutar(
            "crear-empresa-inicial", "--rfc", "X", "--regimen-fiscal", "601", "--codigo-postal", "64000");

        Assert.Equal(1, codigo);
        Assert.Empty(salida);
        var lineas = Lineas(errores);
        Assert.Equal("Uno o más datos no son válidos.", lineas[0]);
        Assert.Contains("  --rfc: El RFC debe tener 12 caracteres (persona moral) o 13 (persona física).", lineas);
        Assert.Contains("  --razon-social: La razón social es obligatoria y admite hasta 300 caracteres.", lineas);
        Assert.Contains("  --correo: Escribe un correo válido, por ejemplo ana@empresa.mx.", lineas);
    }

    [Fact]
    public async Task Crear_empresa_inicial_con_un_correo_existente_lo_explica()
    {
        var correo = $"worker-{Guid.NewGuid():N}@prueba.mx";
        await CrearEmpresa(correo);

        var (codigo, _, errores) = await CrearEmpresa(correo);

        Assert.Equal(1, codigo);
        Assert.Equal($"Ya existe una persona con el correo {correo}.{Environment.NewLine}", errores);
    }

    [Fact]
    public async Task Restablecer_contrasena_imprime_una_temporal_nueva()
    {
        var correo = $"worker-{Guid.NewGuid():N}@prueba.mx";
        var (_, creada, _) = await CrearEmpresa(correo);

        var (codigo, salida, errores) = await Ejecutar("restablecer-contrasena", "--correo", correo.ToUpperInvariant());

        Assert.Equal(0, codigo);
        Assert.Empty(errores);
        var lineas = Lineas(salida);
        Assert.Matches($"^Contraseña temporal de {correo}: [a-z2-9]{{4}}(-[a-z2-9]{{4}}){{3}}$", lineas[0]);
        Assert.Equal("Entrégala por un medio seguro; ZURQEN pedirá cambiarla al entrar.", lineas[1]);
        Assert.NotEqual(Lineas(creada)[2].Split(": ")[1], lineas[0].Split(": ")[1]);
    }

    [Fact]
    public async Task RF_NUC_05_crear_empresa_y_restablecer_contrasena_quedan_en_la_bitacora_como_comandos_de_consola()
    {
        var correo = $"worker-{Guid.NewGuid():N}@prueba.mx";
        var (_, creada, _) = await CrearEmpresa(correo);
        var (_, restablecida, _) = await Ejecutar("restablecer-contrasena", "--correo", correo);

        var registros = await BitacoraDe(correo);

        Assert.Equal(["empresa.creada", "usuario.contrasena-restablecida"], registros.Select(r => r.Accion));
        Assert.All(registros, r =>
        {
            Assert.Equal(OrigenDeRegistro.Consola, r.Origen);
            Assert.Null(r.UsuarioId);
            Assert.Null(r.Ip);
        });
        var empresa = JsonDocument.Parse(registros[0].Despues!).RootElement;
        Assert.Equal("EMPRESA DEL WORKER", empresa.GetProperty("razonSocial").GetString());
        Assert.Equal(correo, empresa.GetProperty("direccion").GetProperty("correo").GetString());
        Assert.Equal(registros[0].EmpresaId, registros[0].EntidadId);
        Assert.True(JsonDocument.Parse(registros[1].Despues!).RootElement.GetProperty("temporal").GetBoolean());
        Assert.All(new[] { Lineas(creada)[2], Lineas(restablecida)[0] }, linea =>
            Assert.DoesNotContain(linea.Split(": ")[1], registros[0].Despues + registros[1].Despues));
    }

    [Fact]
    public async Task Restablecer_contrasena_de_un_correo_que_no_existe_termina_con_1()
    {
        var correo = $"nadie-{Guid.NewGuid():N}@prueba.mx";

        var (codigo, salida, errores) = await Ejecutar("restablecer-contrasena", "--correo", correo);

        Assert.Equal(1, codigo);
        Assert.Empty(salida);
        Assert.Equal($"No existe una persona con el correo {correo}.{Environment.NewLine}", errores);
    }

    [Fact]
    public async Task Restablecer_segundo_factor_lo_confirma()
    {
        var correo = $"worker-{Guid.NewGuid():N}@prueba.mx";
        await CrearEmpresa(correo);

        var (codigo, salida, errores) = await Ejecutar("restablecer-segundo-factor", "--correo", correo.ToUpperInvariant());

        Assert.Equal(0, codigo);
        Assert.Empty(errores);
        Assert.Equal(
            [$"Se quitó el segundo factor de {correo}.", "Si su función lo exige, ZURQEN le pedirá activarlo de nuevo al entrar."],
            Lineas(salida));
    }

    [Fact]
    public async Task RF_NUC_05_restablecer_segundo_factor_queda_en_la_bitacora_como_comando_de_consola()
    {
        var correo = $"worker-{Guid.NewGuid():N}@prueba.mx";
        await CrearEmpresa(correo);

        await Ejecutar("restablecer-segundo-factor", "--correo", correo);

        var registro = (await BitacoraDe(correo))[^1];
        Assert.Equal("segundo-factor.restablecido", registro.Accion);
        Assert.Equal("usuario", registro.Entidad);
        Assert.Equal(OrigenDeRegistro.Consola, registro.Origen);
        Assert.Null(registro.UsuarioId);
        Assert.Null(registro.Ip);
        Assert.False(JsonDocument.Parse(registro.Despues!).RootElement.GetProperty("activo").GetBoolean());
    }

    [Fact]
    public async Task Restablecer_segundo_factor_de_un_correo_que_no_existe_termina_con_1()
    {
        var correo = $"nadie-{Guid.NewGuid():N}@prueba.mx";

        var (codigo, salida, errores) = await Ejecutar("restablecer-segundo-factor", "--correo", correo);

        Assert.Equal(1, codigo);
        Assert.Empty(salida);
        Assert.Equal($"No existe una persona con el correo {correo}.{Environment.NewLine}", errores);
    }

    [Fact]
    public async Task Restablecer_segundo_factor_sin_correo_lo_pide_como_argumento()
    {
        var (codigo, _, errores) = await Ejecutar("restablecer-segundo-factor");

        Assert.Equal(1, codigo);
        Assert.Contains("  --correo: Escribe un correo válido, por ejemplo ana@empresa.mx.", Lineas(errores));
    }

    [Fact]
    public async Task RNF_SEG_06_cambiar_al_mismo_modo_termina_con_1_sin_cambiar_nada()
    {
        // zurqen_test es dedicada para todas las pruebas: cambiarla de verdad detendría los hosts que arrancan en
        // paralelo. El cambio se prueba con dobles en Zurqen.Nucleo.Tests y abajo con el manejador falso.
        await using (var db = Contexto(null, null))
        {
            await new InstalacionRepositorioEf(db)
                .FijarSiFaltaAsync(ModoDeInstalacion.Dedicada, DateTimeOffset.UtcNow, default);
        }

        var (codigo, salida, errores) = await Ejecutar("cambiar-modo-de-instalacion", "--modo", "dedicada");

        Assert.Equal(1, codigo);
        Assert.Empty(salida);
        Assert.Equal($"La instalación ya es Dedicada; no se cambió nada.{Environment.NewLine}", errores);
    }

    [Theory]
    [InlineData(new string[0], "  --modo: Indica el modo: Dedicada o Compartida.")]
    [InlineData(new[] { "--modo", "SaaS" }, "  --modo: El modo debe ser Dedicada o Compartida.")]
    public async Task RNF_SEG_06_cambiar_el_modo_sin_un_modo_valido_lo_pide_como_argumento(
        string[] argumentos, string mensaje)
    {
        var (codigo, _, errores) = await Ejecutar(["cambiar-modo-de-instalacion", .. argumentos]);

        Assert.Equal(1, codigo);
        Assert.Equal(["Uno o más datos no son válidos.", mensaje], Lineas(errores));
    }

    [Theory]
    [InlineData(ModoDeInstalacion.Dedicada, "La instalación pasó de Dedicada a Compartida.")]
    [InlineData(null, "La base no tenía modo de instalación; quedó como Compartida.")]
    public async Task RNF_SEG_06_al_cambiar_el_modo_pide_cambiar_la_configuracion(
        ModoDeInstalacion? anterior, string primeraLinea)
    {
        var salida = new StringWriter();
        using var host = HostDelWorker.Construir(["--environment", "Development"]);
        var comando = host.Services.GetServices<IComandoDeConsola>()
            .Single(c => c.Nombre == "cambiar-modo-de-instalacion");
        var servicios = new ServiceCollection()
            .AddSingleton<IManejador<CambiarModoDeInstalacion, ModoDeInstalacionCambiado>>(
                new CambioFalso(new ModoDeInstalacionCambiado(anterior, ModoDeInstalacion.Compartida)))
            .BuildServiceProvider();

        var codigo = await comando.EjecutarAsync(
            servicios, new ConfigurationBuilder().Build(), salida, TextWriter.Null, default);

        Assert.Equal(0, codigo);
        Assert.Equal(
            [
                primeraLinea,
                "Pon Zurqen:Instalacion=Compartida en la configuración de la API y del Worker antes de volver a "
                + "arrancarlos; con otro valor no arrancan.",
            ],
            Lineas(salida.ToString()));
    }

    private sealed class CambioFalso(ModoDeInstalacionCambiado cambio)
        : IManejador<CambiarModoDeInstalacion, ModoDeInstalacionCambiado>
    {
        public Task<Resultado<ModoDeInstalacionCambiado>> ManejarAsync(
            CambiarModoDeInstalacion solicitud, CancellationToken ct) =>
            Task.FromResult<Resultado<ModoDeInstalacionCambiado>>(cambio);
    }
}
