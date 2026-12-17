using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Aplicacion.Modulos;
using Zurqen.Nucleo.Aplicacion.Permisos;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Dominio.Funciones;
using static Zurqen.Api.Tests.Sesiones;

namespace Zurqen.Api.Tests;

/// <summary>
/// La API con el Núcleo y dos módulos de prueba: Inventario, con un permiso que Ventas tiene por omisión, y Tienda, que
/// depende de Inventario. Así se prueban las reglas sin esperar a que existan Comercial y Facturación.
/// </summary>
public sealed class FabricaConModulosDePrueba : ZurqenApiFactory
{
    public static readonly Permiso VerInventario = new("VerInventarioDePrueba");

    public RelojFalso Reloj { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(s =>
        {
            s.AddSingleton<TimeProvider>(Reloj);
            s.AddSingleton(new ModulosCompuestos(
            [
                new ModuloNucleo().Manifiesto,
                new ManifiestoDeModulo(
                    "inventario",
                    "Inventario",
                    "Existencias de prueba.",
                    false,
                    [],
                    [new DeclaracionDePermiso(
                        VerInventario, "Inventario", "Ver inventario", "Consultar existencias.",
                        PlantillasConPermiso.Ventas)]),
                new ManifiestoDeModulo("tienda", "Tienda", "Ventas de mostrador de prueba.", false, ["inventario"], []),
            ]));
        });
    }
}

/// <summary>
/// RF-NUC-13 de punta a punta: Dirección activa y desactiva módulos con sus dependencias, la sesión y los permisos
/// cambian en la siguiente petición y cada cambio queda en la bitácora (RF-NUC-05).
/// </summary>
public sealed class ModulosApiTests(FabricaConModulosDePrueba fabrica) : IClassFixture<FabricaConModulosDePrueba>
{
    private const string Modulos = "/api/v1/nucleo/modulos";
    private const string Contrasena = "contraseña de prueba larga";

    private async Task<(HttpClient Cliente, PersonaDePrueba Persona)> Direccion()
    {
        var (_, persona) = await ConSesion(fabrica);
        fabrica.Reloj.Avanzar(TimeSpan.FromSeconds(30));
        return (await EntrarConSegundoFactor(fabrica, persona), persona);
    }

    private async Task<HttpClient> Ventas(Guid empresaId)
    {
        var correo = await AgregarPersona(empresaId, Contrasena, Plantilla.Ventas);
        var cliente = Cliente(fabrica);
        Exigir(await IniciarSesion(cliente, correo, Contrasena), HttpStatusCode.OK);
        return cliente;
    }

    private static Task<HttpResponseMessage> Cambiar(HttpClient cliente, string clave, bool? activo) =>
        cliente.PutAsJsonAsync($"{Modulos}/{clave}", new EstadoDeModulo(activo), Json);

    private static async Task<T> Leer<T>(HttpResponseMessage respuesta)
    {
        Exigir(respuesta, HttpStatusCode.OK);
        return (await respuesta.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static async Task<SesionDto> Sesion(HttpClient cliente) =>
        (await cliente.GetFromJsonAsync<SesionDto>(Sesiones.Sesion, Json))!;

    private static async Task<string?> Detalle(HttpResponseMessage respuesta, HttpStatusCode esperado)
    {
        Exigir(respuesta, esperado);
        return (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>(Json))!.Detail;
    }

    [Fact]
    public async Task Una_empresa_nueva_solo_tiene_los_modulos_base()
    {
        var (direccion, _) = await Direccion();

        var modulos = await Leer<List<ModuloDto>>(await direccion.GetAsync(Modulos));

        Assert.Equal(
            [("nucleo", true, true), ("inventario", false, false), ("tienda", false, false)],
            modulos.Select(m => (m.Clave, m.Base || m.Activo, m.Base)));
        Assert.Equal(["inventario"], modulos.Single(m => m.Clave == "tienda").Dependencias);
        Assert.All(modulos, m => Assert.True(m.Contratado));
        var sesion = await Sesion(direccion);
        Assert.Equal(["nucleo"], sesion.Modulos);
        Assert.DoesNotContain(FabricaConModulosDePrueba.VerInventario, sesion.Permisos);
        var matriz = await Leer<MatrizDePermisosDto>(await direccion.GetAsync("/api/v1/nucleo/permisos"));
        Assert.DoesNotContain(matriz.Catalogo, p => p.Permiso == FabricaConModulosDePrueba.VerInventario);
    }

    [Fact]
    public async Task Activar_un_modulo_cambia_la_sesion_y_los_permisos_en_la_siguiente_peticion()
    {
        var (direccion, persona) = await Direccion();
        var ventas = await Ventas(persona.EmpresaId);
        Assert.Empty((await Sesion(ventas)).Permisos);

        var modulos = await Leer<List<ModuloDto>>(await Cambiar(direccion, "inventario", true));

        Assert.True(modulos.Single(m => m.Clave == "inventario").Activo);
        Assert.Equal(["nucleo", "inventario"], (await Sesion(direccion)).Modulos);
        Assert.Contains(FabricaConModulosDePrueba.VerInventario, (await Sesion(direccion)).Permisos);
        Assert.Equal([FabricaConModulosDePrueba.VerInventario], (await Sesion(ventas)).Permisos);
        var bitacora = await Leer<Pagina<RegistroDeBitacoraDto>>(
            await direccion.GetAsync("/api/v1/nucleo/bitacora?accion=modulo.activado"));
        var registro = Assert.Single(bitacora.Elementos);
        Assert.Equal(("modulo", persona.UsuarioId), (registro.Entidad, registro.Usuario!.Id));
        Assert.Contains("\"activo\":true", registro.Despues!.Value.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Las_dependencias_se_respetan_en_ambos_sentidos()
    {
        var (direccion, _) = await Direccion();

        Assert.Equal(
            "Para activar Tienda primero activa: Inventario.",
            await Detalle(await Cambiar(direccion, "tienda", true), HttpStatusCode.UnprocessableEntity));

        Exigir(await Cambiar(direccion, "inventario", true), HttpStatusCode.OK);
        Exigir(await Cambiar(direccion, "tienda", true), HttpStatusCode.OK);

        Assert.Equal(
            "Para desactivar Inventario primero desactiva: Tienda.",
            await Detalle(await Cambiar(direccion, "inventario", false), HttpStatusCode.UnprocessableEntity));

        Exigir(await Cambiar(direccion, "tienda", false), HttpStatusCode.OK);
        var modulos = await Leer<List<ModuloDto>>(await Cambiar(direccion, "inventario", false));
        Assert.Equal(["nucleo"], modulos.Where(m => m.Activo).Select(m => m.Clave));
        Assert.Equal(["nucleo"], (await Sesion(direccion)).Modulos);
    }

    [Fact]
    public async Task Desactivar_conserva_los_ajustes_de_permisos_del_modulo()
    {
        var (direccion, persona) = await Direccion();
        Exigir(await Cambiar(direccion, "inventario", true), HttpStatusCode.OK);
        var ventasId = (await Leer<MatrizDePermisosDto>(await direccion.GetAsync("/api/v1/nucleo/permisos")))
            .Funciones.Single(f => f.Plantilla == Plantilla.Ventas).Id;
        Exigir(
            await direccion.PutAsJsonAsync(
                "/api/v1/nucleo/permisos",
                new CambiarPermisos([new PermisosDeFuncion(ventasId, [], false)]),
                Json),
            HttpStatusCode.OK);
        var ventas = await Ventas(persona.EmpresaId);
        Assert.Empty((await Sesion(ventas)).Permisos);

        Exigir(await Cambiar(direccion, "inventario", false), HttpStatusCode.OK);
        Exigir(await Cambiar(direccion, "inventario", true), HttpStatusCode.OK);

        Assert.Empty((await Sesion(ventas)).Permisos);
    }

    [Fact]
    public async Task Un_modulo_base_no_se_desactiva_y_uno_desconocido_no_existe()
    {
        var (direccion, _) = await Direccion();

        Assert.Equal(
            "Núcleo es un módulo base: siempre está activo.",
            await Detalle(await Cambiar(direccion, "nucleo", false), HttpStatusCode.UnprocessableEntity));
        Assert.Equal(
            "No existe el módulo almacenes.",
            await Detalle(await Cambiar(direccion, "almacenes", true), HttpStatusCode.NotFound));
        var sinEstado = await Cambiar(direccion, "inventario", null);
        Exigir(sinEstado, HttpStatusCode.BadRequest);
        var problema = (await sinEstado.Content.ReadFromJsonAsync<ValidationProblemDetails>(Json))!;
        Assert.Equal(["Indica si el módulo queda activo."], problema.Errors["activo"]);
    }

    [Fact]
    public async Task Sin_el_permiso_AdministrarModulos_responde_403()
    {
        var (_, persona) = await Direccion();
        var ventas = await Ventas(persona.EmpresaId);

        Exigir(await ventas.GetAsync(Modulos), HttpStatusCode.Forbidden);
        Exigir(await Cambiar(ventas, "inventario", true), HttpStatusCode.Forbidden);
        Assert.Equal(["nucleo"], (await Sesion(ventas)).Modulos);
    }

    [Fact]
    public async Task Los_modulos_de_una_empresa_no_cambian_los_de_otra()
    {
        var (direccionA, _) = await Direccion();
        var (direccionB, _) = await Direccion();

        Exigir(await Cambiar(direccionA, "inventario", true), HttpStatusCode.OK);

        Assert.Equal(["nucleo"], (await Sesion(direccionB)).Modulos);
    }
}
