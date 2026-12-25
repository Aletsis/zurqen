using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Comercial.Aplicacion.Productos;
using Zurqen.Comercial.Contratos.Permisos;
using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Comercial.Dominio.Productos;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Aplicacion.Modulos;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;
using static Zurqen.Api.Tests.Sesiones;

namespace Zurqen.Api.Tests;

/// <summary>La API con los catálogos que necesita un producto: zurqen_test no tiene los del SAT.</summary>
public sealed class FabricaDeProductos : ZurqenApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(s => s.AddScoped<ICatalogosSat, Catalogos>());
    }

    private sealed class Catalogos : ICatalogosSat
    {
        public Task<ClaveSat?> ObtenerVigenteAsync(
            CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct) =>
            Task.FromResult((catalogo, clave) is
                (CatalogoSat.ClaveProdServ, "43211503") or (CatalogoSat.ClaveUnidad, "H87")
                or (CatalogoSat.ObjetoImp, "01" or "02") or (CatalogoSat.TasaOCuota, "0.160000")
                ? new ClaveSat(clave, "De prueba", new DateOnly(2022, 1, 1), null, new Dictionary<string, string>
                {
                    ["impuesto"] = "IVA",
                    ["traslado"] = "true",
                })
                : null);

        public async Task<IReadOnlyList<ClaveSat>> ListarVigentesAsync(
            CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct) =>
            await ObtenerVigenteAsync(catalogo, clave, fecha, ct) is { } vigente ? [vigente] : [];
    }
}

/// <summary>RF-COM-03 y RF-NUC-13 de punta a punta: los productos y servicios de la empresa activa.</summary>
public sealed class ProductosApiTests(FabricaDeProductos fabrica) : IClassFixture<FabricaDeProductos>
{
    private const string Ruta = "/api/v1/comercial/productos";
    private const string Contrasena = "contraseña de prueba larga";

    private static ProductoCapturado Laptop =>
        new("Laptop", "LAP-01", "43211503", "H87", "15,999.90", "02", IvaPorDefecto.Tasa16);

    private static CambiosDeProducto Cambios => new("Laptop", "LAP-01", "43211503", "H87", "02", IvaPorDefecto.Tasa16);

    private static async Task<T> Leer<T>(HttpResponseMessage respuesta, HttpStatusCode esperado = HttpStatusCode.OK)
    {
        Exigir(respuesta, esperado);
        return (await respuesta.Content.ReadFromJsonAsync<T>(Json))!;
    }

    /// <summary>Una empresa con Comercial activo: su persona de Dirección y otra de Ventas.</summary>
    private async Task<(HttpClient Direccion, HttpClient Ventas)> ConComercial(params PermisoComercial[] sin)
    {
        var (direccion, persona) = await ConSesion(fabrica);
        Exigir(
            await direccion.PutAsJsonAsync("/api/v1/nucleo/modulos/comercial", new EstadoDeModulo(true), Json),
            HttpStatusCode.OK);
        await using (var db = Contexto(persona.EmpresaId))
        {
            var funcion = db.Funciones.Single(f => f.Plantilla == Plantilla.Ventas);
            db.PermisosDeFuncion.AddRange(sin.Select(p => AjusteDePermiso.Crear(funcion.Id, Permiso.De(p), false)));
            await db.SaveChangesAsync();
        }

        var ventas = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(
            ventas, await AgregarPersona(persona.EmpresaId, Contrasena, Plantilla.Ventas), Contrasena));
        return (direccion, ventas);
    }

    private static Task<HttpResponseMessage> Alta(HttpClient cliente, ProductoCapturado datos) =>
        cliente.PostAsJsonAsync(Ruta, datos, Json);

    private static Task<HttpResponseMessage> Precio(HttpClient cliente, Guid id, string precio) =>
        cliente.PutAsJsonAsync($"{Ruta}/{id}/precio", new PrecioCapturado(precio), Json);

    private static async Task<IReadOnlyList<ProductoDto>> Listar(HttpClient cliente, string consulta = "") =>
        (await Leer<Pagina<ProductoDto>>(await cliente.GetAsync(Ruta + consulta))).Elementos;

    [Fact]
    public async Task Ventas_da_de_alta_busca_edita_y_da_de_baja_un_producto()
    {
        var (direccion, ventas) = await ConComercial();

        var creado = await Leer<ProductoDto>(await Alta(ventas, Laptop), HttpStatusCode.Created);
        Assert.Equal(
            new ProductoDto(creado.Id, "Laptop", "LAP-01", "43211503", "H87", "15999.90", "02", IvaPorDefecto.Tasa16, RetencionDeIva.Ninguna),
            creado);
        Assert.Equal([creado], await Listar(ventas, "?buscar=lap-01%20LÁPTOP"));
        Assert.Empty(await Listar(ventas, "?buscar=tableta"));

        var editado = await Leer<ProductoDto>(await ventas.PutAsJsonAsync(
            $"{Ruta}/{creado.Id}", Cambios with { ObjetoImp = "01", Iva = null }, Json));
        Assert.Equal(creado with { ObjetoImp = "01", Iva = null }, editado);
        Assert.Equal(
            editado with { PrecioUnitario = "0.123456" },
            await Leer<ProductoDto>(await Precio(ventas, creado.Id, "0.123456")));

        Exigir(await ventas.PostAsync($"{Ruta}/{creado.Id}/desactivar", null), HttpStatusCode.NoContent);
        Assert.Empty(await Listar(ventas));
        var otraVez = await Leer<ProblemDetails>(
            await ventas.PutAsJsonAsync($"{Ruta}/{creado.Id}", Cambios, Json), HttpStatusCode.NotFound);
        Assert.Equal("El producto o servicio no existe.", otraVez.Detail);

        var registros = await Leer<Pagina<RegistroDeBitacoraDto>>(await direccion.GetAsync("/api/v1/nucleo/bitacora"));
        Assert.Equal(
            ["producto.desactivado", "producto.precio-cambiado", "producto.editado", "producto.creado"],
            registros.Elementos.Where(r => r.Entidad == "producto").Select(r => r.Accion));
    }

    [Fact]
    public async Task El_precio_viaja_como_texto_y_el_iva_por_su_nombre()
    {
        var (_, ventas) = await ConComercial();

        var json = await Leer<JsonElement>(await Alta(ventas, Laptop), HttpStatusCode.Created);

        Assert.Equal("15999.90", json.GetProperty("precioUnitario").GetString());
        Assert.Equal("Tasa16", json.GetProperty("iva").GetString());
    }

    [Fact]
    public async Task Los_datos_invalidos_son_400_por_campo()
    {
        var (direccion, _) = await ConComercial();

        var vacio = await Leer<ValidationProblemDetails>(
            await direccion.PostAsJsonAsync(Ruta, new { }, Json), HttpStatusCode.BadRequest);
        var sinVigencia = await Leer<ValidationProblemDetails>(
            await Alta(direccion, Laptop with { ClaveUnidad = "ZZZ", Iva = IvaPorDefecto.Tasa8 }),
            HttpStatusCode.BadRequest);
        var busqueda = await Leer<ValidationProblemDetails>(
            await direccion.GetAsync($"{Ruta}?buscar={new string('a', 101)}"), HttpStatusCode.BadRequest);

        Assert.Equal(
            ["claveProdServ", "claveUnidad", "descripcion", "objetoImp", "precioUnitario"], vacio.Errors.Keys.Order());
        Assert.Equal(["claveUnidad", "iva"], sinVigencia.Errors.Keys.Order());
        Assert.Equal(["buscar"], busqueda.Errors.Keys);
    }

    [Fact]
    public async Task RNF_SEG_02_otra_empresa_no_ve_ni_cambia_el_producto()
    {
        var (una, _) = await ConComercial();
        var (otra, _) = await ConComercial();
        var creado = await Leer<ProductoDto>(await Alta(una, Laptop), HttpStatusCode.Created);

        Assert.Empty(await Listar(otra));
        Exigir(await otra.PutAsJsonAsync($"{Ruta}/{creado.Id}", Cambios, Json), HttpStatusCode.NotFound);
        Exigir(await Precio(otra, creado.Id, "1"), HttpStatusCode.NotFound);
        Exigir(await otra.PostAsync($"{Ruta}/{creado.Id}/desactivar", null), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task RF_NUC_13_sin_el_modulo_activo_responde_403()
    {
        var (direccion, _) = await ConSesion(fabrica);

        Exigir(await direccion.GetAsync(Ruta), HttpStatusCode.Forbidden);
        Exigir(await Alta(direccion, Laptop), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RF_NUC_03_ver_productos_no_permite_cambiarlos()
    {
        var (_, lector) = await ConComercial(sin: [PermisoComercial.AdministrarProductos, PermisoComercial.CambiarPrecios]);
        var id = Guid.NewGuid();

        Assert.Empty(await Listar(lector));
        Exigir(await Alta(lector, Laptop), HttpStatusCode.Forbidden);
        Exigir(await lector.PutAsJsonAsync($"{Ruta}/{id}", Cambios, Json), HttpStatusCode.Forbidden);
        Exigir(await Precio(lector, id, "1"), HttpStatusCode.Forbidden);
        Exigir(await lector.PostAsync($"{Ruta}/{id}/desactivar", null), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RF_NUC_03_quien_solo_cambia_precios_no_cambia_lo_demas()
    {
        var (direccion, ventas) = await ConComercial(
            sin: [PermisoComercial.VerProductos, PermisoComercial.AdministrarProductos]);
        var creado = await Leer<ProductoDto>(await Alta(direccion, Laptop), HttpStatusCode.Created);

        Exigir(await Precio(ventas, creado.Id, "14,500"), HttpStatusCode.OK);
        Assert.Equal([creado with { PrecioUnitario = "14500.00" }], await Listar(ventas));
        Exigir(await Alta(ventas, Laptop), HttpStatusCode.Forbidden);
        Exigir(await ventas.PutAsJsonAsync($"{Ruta}/{creado.Id}", Cambios, Json), HttpStatusCode.Forbidden);
        Exigir(await ventas.PostAsync($"{Ruta}/{creado.Id}/desactivar", null), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RF_NUC_03_quien_no_cambia_precios_edita_lo_demas_pero_no_da_de_alta()
    {
        var (direccion, ventas) = await ConComercial(sin: PermisoComercial.CambiarPrecios);
        var creado = await Leer<ProductoDto>(await Alta(direccion, Laptop), HttpStatusCode.Created);

        // Aunque mande un precio, editar no lo cambia.
        var editado = await Leer<ProductoDto>(await ventas.PutAsJsonAsync(
            $"{Ruta}/{creado.Id}", Laptop with { Descripcion = "Tableta", PrecioUnitario = "1" }, Json));

        Assert.Equal(creado with { Descripcion = "Tableta" }, editado);
        Exigir(await Precio(ventas, creado.Id, "1"), HttpStatusCode.Forbidden);
        Exigir(await Alta(ventas, Laptop), HttpStatusCode.Forbidden);
    }

    [Fact]
    public void Los_demas_modulos_pueden_consultar_los_productos()
    {
        using var alcance = fabrica.Services.CreateScope();

        Assert.IsType<ConsultaProductos>(alcance.ServiceProvider.GetRequiredService<IConsultaProductos>());
    }
}
