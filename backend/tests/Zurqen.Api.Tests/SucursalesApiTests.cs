using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Aplicacion.Sucursales;
using Zurqen.Nucleo.Contratos.Sucursales;
using Zurqen.Nucleo.Dominio.Funciones;
using static Zurqen.Api.Tests.Sesiones;

namespace Zurqen.Api.Tests;

/// <summary>RF-NUC-14 de punta a punta: sucursales de la empresa activa.</summary>
public sealed class SucursalesApiTests(FabricaConCatalogos fabrica) : IClassFixture<FabricaConCatalogos>
{
    private const string Ruta = "/api/v1/nucleo/sucursales";
    private const string Contrasena = "contraseña de prueba larga";

    private static async Task<T> Leer<T>(HttpResponseMessage respuesta, HttpStatusCode esperado = HttpStatusCode.OK)
    {
        Exigir(respuesta, esperado);
        return (await respuesta.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static DireccionCapturada Direccion(string cp = "64000") =>
        new("Av. Juárez", "12", null, "Centro", cp, "Monterrey");

    private static Task<HttpResponseMessage> Crear(
        HttpClient cliente, string clave, string nombre = "Norte", string cp = "64000") =>
        cliente.PostAsJsonAsync(Ruta, new CrearSucursal(clave, nombre, Direccion(cp)), Json);

    private static async Task<IReadOnlyList<SucursalDto>> Listar(HttpClient cliente) =>
        (await Leer<Pagina<SucursalDto>>(await cliente.GetAsync(Ruta))).Elementos;

    [Fact]
    public async Task La_empresa_nace_con_su_Matriz_que_no_se_puede_desactivar_hasta_tener_otra()
    {
        var (direccion, _) = await ConSesion(fabrica);
        var matriz = Assert.Single(await Listar(direccion));
        Assert.Equal(("MATRIZ", "Matriz", "64000", true), (matriz.Clave, matriz.Nombre, matriz.CodigoPostal, matriz.Activa));

        var unica = await Leer<ProblemDetails>(
            await direccion.PostAsync($"{Ruta}/{matriz.Id}/desactivar", null), HttpStatusCode.UnprocessableEntity);
        await Leer<SucursalDto>(await Crear(direccion, "NORTE"), HttpStatusCode.Created);
        var desactivada = await Leer<SucursalDto>(await direccion.PostAsync($"{Ruta}/{matriz.Id}/desactivar", null));
        var activada = await Leer<SucursalDto>(await direccion.PostAsync($"{Ruta}/{matriz.Id}/activar", null));

        Assert.Equal(
            "Matriz es la única sucursal activa; activa o agrega otra antes de desactivarla.", unica.Detail);
        Assert.False(desactivada.Activa);
        Assert.Equal(matriz, activada);
    }

    [Fact]
    public async Task Se_agrega_y_se_edita_y_queda_en_la_bitacora()
    {
        var (direccion, _) = await ConSesion(fabrica);

        var creada = await Leer<SucursalDto>(await Crear(direccion, "norte"), HttpStatusCode.Created);
        var editada = await Leer<SucursalDto>(await direccion.PutAsJsonAsync(
            $"{Ruta}/{creada.Id}", new CambiosDeSucursal("SUR", "Sur", Direccion()), Json));

        Assert.Equal(new SucursalDto(
            creada.Id, "NORTE", "Norte", "64000",
            new DireccionDto("Av. Juárez", "12", null, "Centro", "64000", "Monterrey", "De prueba"), true), creada);
        Assert.Equal(creada with { Clave = "SUR", Nombre = "Sur" }, editada);
        Assert.Equal(editada, (await Listar(direccion)).Single(s => s.Id == creada.Id));
        var registros = await Leer<Pagina<RegistroDeBitacoraDto>>(
            await direccion.GetAsync("/api/v1/nucleo/bitacora?accion=sucursal.editada"));
        Assert.Equal("NORTE", registros.Elementos[0].Antes!.Value.GetProperty("clave").GetString());
        Assert.Equal("SUR", registros.Elementos[0].Despues!.Value.GetProperty("clave").GetString());
    }

    [Fact]
    public async Task Los_rechazos_dicen_que_corregir()
    {
        var (direccion, _) = await ConSesion(fabrica);
        var (otra, _) = await ConSesion(fabrica);
        var ajena = (await Listar(otra))[0];

        var sinVigencia = await Leer<ValidationProblemDetails>(
            await Crear(direccion, "NORTE", cp: "99999"), HttpStatusCode.BadRequest);
        var repetida = await Leer<ProblemDetails>(await Crear(direccion, "matriz"), HttpStatusCode.Conflict);
        var deOtraEmpresa = await Leer<ProblemDetails>(
            await direccion.PutAsJsonAsync($"{Ruta}/{ajena.Id}", new CambiosDeSucursal("X", "X", Direccion()), Json),
            HttpStatusCode.NotFound);

        Assert.Equal(["direccion.codigoPostal"], sinVigencia.Errors.Keys);
        Assert.Equal("Ya hay otra sucursal con la clave MATRIZ.", repetida.Detail);
        Assert.Equal("La sucursal no existe.", deOtraEmpresa.Detail);
        Assert.Equal(ajena, Assert.Single(await Listar(otra)));
    }

    [Fact]
    public async Task Sin_ConfigurarEmpresa_no_se_ven_ni_se_cambian()
    {
        var persona = await CrearEmpresaConDireccion(fabrica);
        var cliente = Cliente(fabrica);
        var correo = await AgregarPersona(persona.EmpresaId, Contrasena, Plantilla.Ventas);
        await LeerInicio(await IniciarSesion(cliente, correo, Contrasena));

        Exigir(await cliente.GetAsync(Ruta), HttpStatusCode.Forbidden);
        Exigir(await Crear(cliente, "NORTE"), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Quien_administra_series_las_lee_pero_no_las_cambia()
    {
        var persona = await CrearEmpresaConDireccion(fabrica);
        var cliente = Cliente(fabrica);
        var correo = await AgregarPersona(persona.EmpresaId, Contrasena, Plantilla.Administracion);
        await LeerInicio(await IniciarSesion(cliente, correo, Contrasena));

        var matriz = Assert.Single(await Listar(cliente));

        Exigir(await Crear(cliente, "NORTE"), HttpStatusCode.Forbidden);
        Exigir(
            await cliente.PutAsJsonAsync($"{Ruta}/{matriz.Id}", new CambiosDeSucursal("X", "X", Direccion()), Json),
            HttpStatusCode.Forbidden);
        Exigir(await cliente.PostAsync($"{Ruta}/{matriz.Id}/desactivar", null), HttpStatusCode.Forbidden);
        Exigir(await cliente.PostAsync($"{Ruta}/{matriz.Id}/activar", null), HttpStatusCode.Forbidden);
    }

    [Fact]
    public void Los_demas_modulos_pueden_consultar_las_sucursales()
    {
        using var alcance = fabrica.Services.CreateScope();

        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<IConsultaSucursales>());
    }
}
