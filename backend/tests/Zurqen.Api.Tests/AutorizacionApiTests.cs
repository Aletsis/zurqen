using Zurqen.Compartido.Dominio;
using System.Net.Http.Json;
using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Infraestructura.Autenticacion;
using static Zurqen.Api.Tests.Sesiones;

namespace Zurqen.Api.Tests;

/// <summary>
/// RF-NUC-03 (S1, D5): cada endpoint declara su permiso, lo no permitido se niega con 403, y un ajuste de la empresa
/// aplica en la siguiente petición, sin cerrar sesión.
/// </summary>
public sealed class AutorizacionApiTests(ZurqenApiFactory fabrica) : IClassFixture<ZurqenApiFactory>
{
    private const string Series = "/api/v1/nucleo/series";
    private const string Bitacora = "/api/v1/nucleo/bitacora";
    private const string Contrasena = "contraseña de prueba larga";

    /// <summary>Políticas propias de la sesión: consultarla, cambiar la contraseña temporal y activar el segundo factor.</summary>
    private static readonly string[] PoliticasDeSesion =
        [RegistroDeAutenticacion.PoliticaDeSesion, RegistroDeAutenticacion.PoliticaDeActivacion];

    [Fact]
    public void Todo_endpoint_de_la_API_declara_su_permiso_o_que_es_publico()
    {
        var endpoints = fabrica.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("/api/v1/", StringComparison.Ordinal))
            .ToList();
        var permisos = fabrica.Services.GetRequiredService<CatalogoDePermisos>().Todos
            .Select(d => d.Permiso.Nombre)
            .ToHashSet();

        var sinDeclarar = endpoints
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .Where(e => !e.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(a =>
                a.Policy is { } politica
                && (PoliticasDeSesion.Contains(politica) || EsPermisoExistente(politica, permisos))))
            .Select(e => $"{string.Join(",", e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [])} "
                + e.RoutePattern.RawText)
            .ToList();

        Assert.NotEmpty(endpoints);
        Assert.True(sinDeclarar.Count == 0, "Endpoints sin permiso ni AllowAnonymous: " + string.Join("; ", sinDeclarar));
    }

    /// <summary>Que cada permiso de la política lo publique el manifiesto de algún módulo (RNF-MAN-03).</summary>
    private static bool EsPermisoExistente(string politica, IReadOnlySet<string> existentes) =>
        AutorizacionPorPermiso.PermisosDe(politica) is { } permisos
        && permisos.All(existentes.Contains);

    /// <summary>RF-NUC-13: el host agrega <c>ModuloActivo:&lt;clave&gt;</c> a todo lo de un módulo que no es base.</summary>
    [Fact]
    public void Solo_las_rutas_de_los_modulos_que_no_son_base_exigen_que_esten_activos()
    {
        var manifiestos = fabrica.Services.GetRequiredService<ModulosCompuestos>().Manifiestos;
        var endpoints = fabrica.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("/api/v1/", StringComparison.Ordinal))
            .ToList();

        Assert.All(endpoints, e =>
        {
            var clave = e.RoutePattern.RawText!.Split('/')[3];
            var manifiesto = Assert.Single(manifiestos, m => m.Clave == clave);
            var exigeActivo = e.Metadata.GetOrderedMetadata<IAuthorizeData>()
                .Any(a => a.Policy == AutorizacionPorModulo.PrefijoDePolitica + clave);
            Assert.Equal(!manifiesto.EsBase, exigeActivo);
        });
    }

    [Fact]
    public void El_modulo_inactivo_se_explica_antes_que_el_permiso_que_falta()
    {
        using var alcance = fabrica.Services.CreateScope();
        var manejadores = alcance.ServiceProvider.GetServices<IAuthorizationHandler>().Select(m => m.GetType()).ToList();

        Assert.True(
            manejadores.IndexOf(typeof(ManejadorDelSegundoFactor)) < manejadores.IndexOf(typeof(ManejadorDeModuloActivo))
            && manejadores.IndexOf(typeof(ManejadorDeModuloActivo)) < manejadores.IndexOf(typeof(ManejadorDePermisos)),
            string.Join(", ", manejadores.Select(m => m.Name)));
    }

    [Fact]
    public void Las_series_exigen_administrar_series_y_la_bitacora_verla()
    {
        var politicas = fabrica.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.Contains("/series") || e.RoutePattern.RawText!.Contains("/bitacora"))
            .Select(e => (e.RoutePattern.RawText, Politica: e.Metadata.GetMetadata<IAuthorizeData>()?.Policy))
            .ToList();

        Assert.Equal(9, politicas.Count);
        Assert.All(politicas.Where(p => p.RawText!.Contains("/series")), p => Assert.Equal("Permiso:AdministrarSeries", p.Politica));
        var deLaBitacora = politicas.Where(p => p.RawText!.Contains("/bitacora")).ToList();
        Assert.Equal(2, deLaBitacora.Count);
        Assert.All(deLaBitacora, p => Assert.Equal("Permiso:VerBitacora", p.Politica));
    }

    [Fact]
    public async Task Una_politica_por_permiso_conserva_los_requisitos_de_la_sesion_completa()
    {
        var proveedor = fabrica.Services.GetRequiredService<IAuthorizationPolicyProvider>();

        var politica = (await proveedor.GetPolicyAsync("Permiso:VerBitacora"))!;
        var otra = await proveedor.GetPolicyAsync(RegistroDeAutenticacion.PoliticaDeSesion);

        Assert.Equal(
            [typeof(RequisitoDeSesion), typeof(RequisitoSinContrasenaTemporal), typeof(RequisitoDeSegundoFactor),
                typeof(RequisitoDePermiso)],
            politica.Requirements.Select(r => r.GetType()));
        Assert.Equal(new RequisitoDePermiso("VerBitacora"), politica.Requirements[^1]);
        Assert.DoesNotContain(otra!.Requirements, r => r is RequisitoDePermiso);
        Assert.Null(await proveedor.GetPolicyAsync("NoExiste"));
    }

    private async Task<(HttpClient Cliente, Guid EmpresaId)> Entrar(params Plantilla[] funciones)
    {
        var persona = await CrearEmpresaConDireccion(fabrica);
        var correo = await AgregarPersona(persona.EmpresaId, Contrasena, funciones);
        var cliente = Cliente(fabrica);
        Exigir(await IniciarSesion(cliente, correo, Contrasena), HttpStatusCode.OK);
        return (cliente, persona.EmpresaId);
    }

    private static async Task Ajustar(Guid empresaId, Plantilla plantilla, Permiso permiso, bool concedido)
    {
        await using var db = Contexto(empresaId);
        var funcion = await db.Funciones.SingleAsync(f => f.Plantilla == plantilla);
        db.PermisosDeFuncion.Add(AjusteDePermiso.Crear(funcion.Id, permiso, concedido));
        await db.SaveChangesAsync();
    }

    private static async Task ExigirSegundoFactor(Guid empresaId, Plantilla plantilla)
    {
        await using var db = Contexto(empresaId);
        var funcion = await db.Funciones.SingleAsync(f => f.Plantilla == plantilla);
        Assert.True(funcion.ExigirSegundoFactor(true).EsExito);
        await db.SaveChangesAsync();
    }

    private static async Task<string?> Motivo(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>(Json))!.Detail;

    [Fact]
    public async Task Ventas_recibe_403_al_llamar_directamente_a_lo_que_no_puede()
    {
        var (ventas, _) = await Entrar(Plantilla.Ventas);

        var series = await ventas.GetAsync(Series);
        var crear = await ventas.PostAsJsonAsync(Series, new { sucursalId = Guid.NewGuid(), tipoDocumento = "Factura", prefijo = "V" });
        var bitacora = await ventas.GetAsync(Bitacora);

        Assert.All(new[] { series, crear, bitacora }, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
        Assert.Equal("No tienes permiso para realizar esta acción.", await Motivo(series));
        Assert.Equal("No tienes permiso para realizar esta acción.", await Motivo(crear));
    }

    [Fact]
    public async Task Administracion_puede_lo_que_le_da_la_matriz_predeterminada()
    {
        var (administracion, _) = await Entrar(Plantilla.Administracion);

        Assert.Equal(HttpStatusCode.OK, (await administracion.GetAsync(Series)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await administracion.GetAsync(Bitacora)).StatusCode);
        var sesion = await administracion.GetFromJsonAsync<SesionDto>(Sesion, Json);
        Assert.Equal(
            [
                PermisosDelNucleo.VerBitacora, PermisosDelNucleo.AdministrarSeries, PermisosDelNucleo.VerFacturas,
                PermisosDelNucleo.Timbrar, PermisosDelNucleo.Cancelar, PermisosDelNucleo.VerCatalogosSat,
            ],
            sesion!.Permisos);
    }

    [Fact]
    public async Task Un_permiso_concedido_aplica_en_la_siguiente_peticion_sin_cerrar_sesion()
    {
        var (ventas, empresaId) = await Entrar(Plantilla.Ventas);
        Assert.Equal(HttpStatusCode.Forbidden, (await ventas.GetAsync(Bitacora)).StatusCode);

        await Ajustar(empresaId, Plantilla.Ventas, PermisosDelNucleo.VerBitacora, true);

        Assert.Equal(HttpStatusCode.OK, (await ventas.GetAsync(Bitacora)).StatusCode);
        Assert.Equal(
            [PermisosDelNucleo.VerBitacora, PermisosDelNucleo.VerCatalogosSat],
            (await ventas.GetFromJsonAsync<SesionDto>(Sesion, Json))!.Permisos);
    }

    [Fact]
    public async Task Un_permiso_negado_aplica_en_la_siguiente_peticion()
    {
        var (administracion, empresaId) = await Entrar(Plantilla.Administracion);
        Assert.Equal(HttpStatusCode.OK, (await administracion.GetAsync(Series)).StatusCode);

        await Ajustar(empresaId, Plantilla.Administracion, PermisosDelNucleo.AdministrarSeries, false);

        Assert.Equal(HttpStatusCode.Forbidden, (await administracion.GetAsync(Series)).StatusCode);
    }

    [Fact]
    public async Task Si_la_empresa_vuelve_obligatorio_el_segundo_factor_de_Ventas_en_su_siguiente_clic_debe_activarlo()
    {
        var (ventas, empresaId) = await Entrar(Plantilla.Ventas);
        await Ajustar(empresaId, Plantilla.Ventas, PermisosDelNucleo.VerBitacora, true);
        Assert.Equal(HttpStatusCode.OK, (await ventas.GetAsync(Bitacora)).StatusCode);

        await ExigirSegundoFactor(empresaId, Plantilla.Ventas);

        var bitacora = await ventas.GetAsync(Bitacora);
        var sesion = await ventas.GetFromJsonAsync<SesionDto>(Sesion, Json);
        Assert.Equal(HttpStatusCode.Forbidden, bitacora.StatusCode);
        Assert.Equal(MensajesDeSegundoFactor.Obligatorio, await Motivo(bitacora));
        Assert.True(sesion!.SegundoFactor.Obligatorio);
        Assert.True(sesion.SegundoFactor.DebeActivar);
    }

    [Fact]
    public async Task Sin_permiso_y_sin_segundo_factor_el_403_explica_primero_el_segundo_factor()
    {
        var (ventas, empresaId) = await Entrar(Plantilla.Ventas);
        await ExigirSegundoFactor(empresaId, Plantilla.Ventas);

        var series = await ventas.GetAsync(Series);

        Assert.Equal(HttpStatusCode.Forbidden, series.StatusCode);
        Assert.Equal(MensajesDeSegundoFactor.Obligatorio, await Motivo(series));
    }

    [Fact]
    public async Task Los_ajustes_de_otra_empresa_no_cambian_los_permisos()
    {
        var (ventas, _) = await Entrar(Plantilla.Ventas);
        var otra = await CrearEmpresaConDireccion(fabrica);

        await Ajustar(otra.EmpresaId, Plantilla.Ventas, PermisosDelNucleo.VerBitacora, true);

        Assert.Equal(HttpStatusCode.Forbidden, (await ventas.GetAsync(Bitacora)).StatusCode);
    }

    [Fact]
    public async Task Sin_sesion_un_endpoint_con_permiso_responde_401()
    {
        var respuesta = await Cliente(fabrica).GetAsync(Series);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Equal("Inicia sesión para continuar.", await Motivo(respuesta));
    }
}
