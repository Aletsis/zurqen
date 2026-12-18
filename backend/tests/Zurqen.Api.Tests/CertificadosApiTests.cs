using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.Cifrado;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Aplicacion.Certificados;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Dominio.Certificados;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Tests.Soporte;
using static Zurqen.Api.Tests.Sesiones;

namespace Zurqen.Api.Tests;

/// <summary>RF-NUC-07, RF-NUC-08 y RNF-SEG-03 de punta a punta: CSD y e.firma de la empresa activa.</summary>
public sealed class CertificadosApiTests(ZurqenApiFactory fabrica) : IClassFixture<ZurqenApiFactory>
{
    private const string Ruta = "/api/v1/nucleo/certificados";

    private static async Task<T> Leer<T>(HttpResponseMessage respuesta, HttpStatusCode esperado = HttpStatusCode.OK)
    {
        Exigir(respuesta, esperado);
        return (await respuesta.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static async Task<(HttpClient Cliente, Guid EmpresaId, string Rfc)> Direccion(
        WebApplicationFactory<Program> fabrica)
    {
        var (cliente, persona) = await ConSesion(fabrica);
        return (cliente, persona.EmpresaId,
            (await Leer<EmpresaDto>(await cliente.GetAsync("/api/v1/nucleo/empresa"))).Rfc);
    }

    private static Task<HttpResponseMessage> Subir(HttpClient cliente, string tipo, ArchivosDePrueba archivos) =>
        cliente.PostAsync($"{Ruta}/{tipo}", new MultipartFormDataContent
        {
            { new ByteArrayContent(archivos.Certificado), "certificado", "csd.cer" },
            { new ByteArrayContent(archivos.Llave), "llave", "csd.key" },
            { new StringContent(archivos.Contrasena), "contrasena" },
        });

    private static async Task<string> Rechazo(HttpResponseMessage respuesta) =>
        (await Leer<ProblemDetails>(respuesta, HttpStatusCode.UnprocessableEntity)).Detail!;

    [Fact]
    public async Task Direccion_sube_el_CSD_y_la_e_firma_y_quedan_en_la_bitacora()
    {
        var (cliente, _, rfc) = await Direccion(fabrica);
        Assert.Equal(new CertificadosDto(null, null), await Leer<CertificadosDto>(await cliente.GetAsync(Ruta)));

        var csd = await Leer<CertificadoDto>(await Subir(cliente, "csd", CertificadosDePrueba.Csd($"{rfc} / LOAA800101AB1")));
        var eFirma = await Leer<CertificadoDto>(await Subir(cliente, "efirma", CertificadosDePrueba.EFirma(rfc)));
        var nuevo = await Leer<CertificadoDto>(
            await Subir(cliente, "csd", CertificadosDePrueba.Csd(rfc, "30001000000500009999")));

        Assert.Equal((CertificadosDePrueba.Numero, rfc, EstadoDeCertificado.Vigente), (csd.Numero, csd.Rfc, csd.Estado));
        Assert.Equal(new CertificadosDto(nuevo, eFirma), await Leer<CertificadosDto>(await cliente.GetAsync(Ruta)));
        var registros = (await Leer<Pagina<RegistroDeBitacoraDto>>(
            await cliente.GetAsync("/api/v1/nucleo/bitacora?accion=csd.reemplazado"))).Elementos;
        Assert.Equal(csd.Numero, registros[0].Antes!.Value.GetProperty("numero").GetString());
        Assert.Equal(nuevo.Numero, registros[0].Despues!.Value.GetProperty("numero").GetString());
    }

    [Fact]
    public async Task Los_rechazos_dicen_que_corregir_y_no_guardan_nada()
    {
        var (cliente, _, rfc) = await Direccion(fabrica);
        var bueno = CertificadosDePrueba.Csd(rfc);

        Assert.StartsWith("La contraseña no abre", await Rechazo(await Subir(cliente, "csd", bueno with { Contrasena = "x" })));
        Assert.StartsWith("Estos archivos son de una e.firma", await Rechazo(await Subir(cliente, "csd", CertificadosDePrueba.EFirma(rfc))));
        Assert.StartsWith("Estos archivos son de un CSD", await Rechazo(await Subir(cliente, "efirma", bueno)));
        Assert.StartsWith("El certificado es del RFC XYZ010101AB1", await Rechazo(await Subir(cliente, "csd", CertificadosDePrueba.Csd("XYZ010101AB1"))));
        var alReves = await Leer<ValidationProblemDetails>(
            await Subir(cliente, "csd", new ArchivosDePrueba(bueno.Llave, bueno.Certificado, "x")), HttpStatusCode.BadRequest);
        var vacio = await Leer<ValidationProblemDetails>(
            await cliente.PostAsync($"{Ruta}/csd", new MultipartFormDataContent { { new StringContent(""), "contrasena" } }),
            HttpStatusCode.BadRequest);

        Assert.Equal(["certificado", "llave"], alReves.Errors.Keys.Order());
        Assert.Equal(["certificado", "contrasena", "llave"], vacio.Errors.Keys.Order());
        Assert.Equal(new CertificadosDto(null, null), await Leer<CertificadosDto>(await cliente.GetAsync(Ruta)));
    }

    [Fact]
    public async Task RNF_SEG_03_ni_la_llave_ni_la_contrasena_salen_en_la_respuesta_los_registros_o_la_base()
    {
        var registros = new RegistrosEnMemoria();
        await using var conRegistros = fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddLogging(l => l.AddProvider(registros).AddFilter<RegistrosEnMemoria>(null, LogLevel.Trace))));
        var (cliente, empresaId, rfc) = await Direccion(conRegistros);
        const string Contrasena = "contraseña-irrepetible-del-csd";
        var archivos = CertificadosDePrueba.Csd(rfc) with { Llave = CertificadosDePrueba.Key(Contrasena), Contrasena = Contrasena };

        var respuesta = await Subir(cliente, "csd", archivos);
        Exigir(respuesta, HttpStatusCode.OK);
        Exigir(await Subir(cliente, "csd", archivos with { Contrasena = Contrasena + "-mal" }), HttpStatusCode.UnprocessableEntity);

        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        Assert.DoesNotContain(Contrasena, cuerpo);
        Assert.Contains(registros.Textos, t => t.Contains("INSERT INTO nucleo.certificados", StringComparison.Ordinal));
        Assert.DoesNotContain(registros.Textos, t => t.Contains(Contrasena, StringComparison.Ordinal));
        await using var db = Contexto(empresaId);
        var guardado = await db.Certificados.AsNoTracking().SingleAsync();
        foreach (var sobre in new[] { guardado.LlavePrivada.Sobre, guardado.Contrasena.Sobre })
        {
            Assert.Equal(-1, sobre.AsSpan().IndexOf(archivos.Llave.AsSpan(0, 32)));
            Assert.Equal(-1, sobre.AsSpan().IndexOf(Encoding.UTF8.GetBytes(Contrasena)));
        }

        var cifrador = conRegistros.Services.GetRequiredService<ICifradorDeSecretos>();
        Assert.Equal(archivos.Llave, cifrador.Descifrar(
            guardado.LlavePrivada, Certificado.ContextoDeLaLlave(guardado.EmpresaId, guardado.Numero)));
        Assert.Equal(Contrasena, Encoding.UTF8.GetString(cifrador.Descifrar(
            guardado.Contrasena, Certificado.ContextoDeLaContrasena(guardado.EmpresaId, guardado.Numero))));
    }

    /// <summary>El servidor de pruebas no aplica el tope (lo hace Kestrel); se revisa que los endpoints lo declaren.</summary>
    [Theory]
    [InlineData("SubirCsd")]
    [InlineData("SubirEFirma")]
    public void RNF_SEG_03_la_peticion_cabe_en_memoria_y_no_pasa_por_un_temporal_del_disco(string nombre)
    {
        var endpoint = fabrica.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Single(e => e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == nombre);

        var tope = endpoint.Metadata.GetMetadata<IRequestSizeLimitMetadata>()!.MaxRequestBodySize;

        Assert.Equal(48 * 1024, tope);
        Assert.True(tope < new Microsoft.AspNetCore.Http.Features.FormOptions().MemoryBufferThreshold);
    }

    [Theory]
    [InlineData(Plantilla.Ventas)]
    [InlineData(Plantilla.Administracion)]
    public async Task Sin_ConfigurarCertificados_no_se_ven_ni_se_cambian(Plantilla funcion)
    {
        var persona = await CrearEmpresaConDireccion(fabrica);
        const string Contrasena = "contraseña de prueba larga";
        var cliente = Cliente(fabrica);
        var correo = await AgregarPersona(persona.EmpresaId, Contrasena, funcion);
        await LeerInicio(await IniciarSesion(cliente, correo, Contrasena));

        Exigir(await cliente.GetAsync(Ruta), HttpStatusCode.Forbidden);
        Exigir(await Subir(cliente, "csd", CertificadosDePrueba.Csd("ABC010101AB1")), HttpStatusCode.Forbidden);
        Exigir(await Subir(cliente, "efirma", CertificadosDePrueba.EFirma("ABC010101AB1")), HttpStatusCode.Forbidden);
    }

    /// <summary>Todo lo que la API escribiría en sus registros, con el máximo detalle.</summary>
    private sealed class RegistrosEnMemoria : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Textos { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Textos.Enqueue($"{formatter(state, exception)} {exception}");

        public void Dispose()
        {
        }
    }
}
