using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Comercial.Aplicacion.Clientes;
using Zurqen.Comercial.Contratos.Clientes;
using Zurqen.Comercial.Contratos.Permisos;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Aplicacion.Modulos;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;
using Zurqen.Nucleo.Tests.Soporte;
using static Zurqen.Api.Tests.Sesiones;

namespace Zurqen.Api.Tests;

/// <summary>La API con los catálogos que necesita un cliente: zurqen_test no tiene los del SAT.</summary>
public sealed class FabricaDeClientes : ZurqenApiFactory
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
                (CatalogoSat.RegimenFiscal, "601" or "616") or (CatalogoSat.UsoCfdi, "G03" or "S01")
                or (CatalogoSat.CodigoPostal, "64000")
                ? new ClaveSat(clave, "De prueba", new DateOnly(2022, 1, 1), null, new Dictionary<string, string>
                {
                    ["moral"] = "true",
                    ["fisica"] = clave is "601" ? "false" : "true",
                    ["regimenesReceptor"] = clave is "S01" ? "601,616" : "601",
                })
                : null);

        public async Task<IReadOnlyList<ClaveSat>> ListarVigentesAsync(
            CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct) =>
            await ObtenerVigenteAsync(catalogo, clave, fecha, ct) is { } vigente ? [vigente] : [];
    }
}

/// <summary>RF-COM-01, RF-COM-02 y RF-NUC-13 de punta a punta: los clientes de la empresa activa.</summary>
public sealed class ClientesApiTests(FabricaDeClientes fabrica) : IClassFixture<FabricaDeClientes>
{
    private const string Ruta = "/api/v1/comercial/clientes";
    private const string Contrasena = "contraseña de prueba larga";

    private static async Task<T> Leer<T>(HttpResponseMessage respuesta, HttpStatusCode esperado = HttpStatusCode.OK)
    {
        Exigir(respuesta, esperado);
        return (await respuesta.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static async Task Modulo(HttpClient direccion, bool activo) => Exigir(
        await direccion.PutAsJsonAsync("/api/v1/nucleo/modulos/comercial", new EstadoDeModulo(activo), Json),
        HttpStatusCode.OK);

    /// <summary>Una empresa con Comercial activo: su persona de Dirección y otra de Ventas.</summary>
    private async Task<(HttpClient Direccion, HttpClient Ventas)> ConComercial()
    {
        var (direccion, persona) = await ConSesion(fabrica);
        await Modulo(direccion, true);
        var ventas = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(
            ventas, await AgregarPersona(persona.EmpresaId, Contrasena, Plantilla.Ventas), Contrasena));
        return (direccion, ventas);
    }

    private static CrearCliente Datos(string rfc, string nombre = "Aceros") =>
        new(nombre, Fiscales(rfc), "pagos@aceros.mx", "81 1234 5678");

    private static DatosFiscalesCapturados Fiscales(string rfc, string uso = "G03") =>
        new(rfc, "ACEROS DEL NORTE", "601", uso, Domicilio);

    private static DireccionCapturada Domicilio => new("Av. Constitución", "100", null, "Centro", "64000", "Monterrey");

    /// <summary>El falso catálogo da "De prueba" como estado de cualquier código postal.</summary>
    private static DireccionDto Monterrey => new("Av. Constitución", "100", null, "Centro", "64000", "Monterrey", "De prueba");

    private static Task<HttpResponseMessage> Alta(HttpClient cliente, CrearCliente datos) =>
        cliente.PostAsJsonAsync(Ruta, datos, Json);

    private static async Task<IReadOnlyList<ClienteDto>> Listar(HttpClient cliente, string consulta = "") =>
        (await Leer<Pagina<ClienteDto>>(await cliente.GetAsync(Ruta + consulta))).Elementos;

    [Fact]
    public async Task Ventas_da_de_alta_busca_edita_y_da_de_baja_un_cliente()
    {
        var (direccion, ventas) = await ConComercial();
        var rfc = RfcDePrueba.Moral();

        var creado = await Leer<ClienteDto>(await Alta(ventas, Datos(rfc.ToLowerInvariant())), HttpStatusCode.Created);
        Assert.Equal(
            new ClienteDto(
                creado.Id,
                "Aceros",
                new DatosFiscalesDeClienteDto(rfc, "ACEROS DEL NORTE", "601", "64000", "G03", Monterrey),
                "pagos@aceros.mx",
                "8112345678"),
            creado);
        Assert.Equal([creado], await Listar(ventas, $"?buscar={rfc[..5]}%20norté"));
        Assert.Empty(await Listar(ventas, "?buscar=sur"));

        var editado = await Leer<ClienteDto>(await ventas.PutAsJsonAsync(
            $"{Ruta}/{creado.Id}", new CambiosDeCliente("Aceros Sur", Fiscales(rfc, "S01"), null, null), Json));
        Assert.Equal(
            new ClienteDto(
                creado.Id, "Aceros Sur", creado.DatosFiscales! with { UsoCfdi = "S01" }, Correo: null, Telefono: null),
            editado);

        Exigir(await ventas.PostAsync($"{Ruta}/{creado.Id}/desactivar", null), HttpStatusCode.NoContent);
        Assert.Empty(await Listar(ventas));
        var otraVez = await Leer<ProblemDetails>(
            await ventas.PostAsync($"{Ruta}/{creado.Id}/desactivar", null), HttpStatusCode.NotFound);
        Assert.Equal("El cliente no existe.", otraVez.Detail);

        var registros = await Leer<Pagina<RegistroDeBitacoraDto>>(await direccion.GetAsync("/api/v1/nucleo/bitacora"));
        Assert.Equal(
            ["cliente.desactivado", "cliente.editado", "cliente.creado"],
            registros.Elementos.Where(r => r.Entidad == "cliente").Select(r => r.Accion));
    }

    [Fact]
    public async Task RF_COM_02_el_rfc_repetido_es_409_y_otra_empresa_si_puede_usarlo()
    {
        var (una, _) = await ConComercial();
        var (otra, _) = await ConComercial();
        var rfc = RfcDePrueba.Moral();
        Exigir(await Alta(una, Datos(rfc)), HttpStatusCode.Created);

        var repetido = await Leer<ProblemDetails>(await Alta(una, Datos(rfc, "OTRO")), HttpStatusCode.Conflict);

        Assert.Equal($"Ya hay un cliente con el RFC {rfc}.", repetido.Detail);
        Assert.Empty(await Listar(otra));
        Exigir(await Alta(otra, Datos(rfc)), HttpStatusCode.Created);
    }

    [Fact]
    public async Task Los_datos_invalidos_son_400_por_campo()
    {
        var (direccion, _) = await ConComercial();

        var malFormado = await Leer<ValidationProblemDetails>(
            await Alta(direccion, new CrearCliente(null, new DatosFiscalesCapturados(null, null, null, null, null), "x", "1")), HttpStatusCode.BadRequest);
        var sinVigencia = await Leer<ValidationProblemDetails>(
            await Alta(direccion, Datos("") with
            {
                DatosFiscales = Fiscales(RfcDePrueba.Moral(), "Z99") with { RegimenFiscal = "609" },
            }),
            HttpStatusCode.BadRequest);
        var busqueda = await Leer<ValidationProblemDetails>(
            await direccion.GetAsync($"{Ruta}?buscar={new string('a', 101)}"), HttpStatusCode.BadRequest);

        Assert.Equal(
            [
                "correo", "domicilio.calle", "domicilio.codigoPostal", "domicilio.colonia", "domicilio.municipio",
                "domicilio.numeroExterior", "nombre", "nombreFiscal", "regimenFiscal", "rfc", "telefono", "usoCfdi",
            ],
            malFormado.Errors.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["regimenFiscal", "usoCfdi"], sinVigencia.Errors.Keys.Order());
        Assert.Equal(["buscar"], busqueda.Errors.Keys);
    }

    [Fact]
    public async Task El_publico_en_general_se_registra_con_616_y_S01()
    {
        var (direccion, _) = await ConComercial();
        var fiscales = new DatosFiscalesCapturados(
            Rfc.PublicoEnGeneral, "PUBLICO EN GENERAL", "616", "S01", new DireccionCapturada(null, null, null, null, "64000", null));
        var publico = new CrearCliente("Mostrador", fiscales, null, null);

        var error = await Leer<ValidationProblemDetails>(
            await Alta(direccion, publico with { DatosFiscales = fiscales with { UsoCfdi = "G03" } }), HttpStatusCode.BadRequest);

        Assert.Equal(["El público en general lleva el uso de CFDI S01."], error.Errors["usoCfdi"]);
        var creado = await Leer<ClienteDto>(await Alta(direccion, publico), HttpStatusCode.Created);
        Assert.Equal(("64000", null), (creado.DatosFiscales!.CodigoPostal, creado.DatosFiscales.Domicilio));
    }

    [Fact]
    public async Task RF_COM_01_un_prospecto_se_registra_solo_con_su_nombre()
    {
        var (_, ventas) = await ConComercial();

        var creado = await Leer<ClienteDto>(
            await ventas.PostAsJsonAsync(Ruta, new { nombre = "Prospecto" }, Json), HttpStatusCode.Created);

        Assert.Equal(new ClienteDto(creado.Id, "Prospecto", null, null, null), creado);
        Assert.Equal([creado], await Listar(ventas, "?buscar=prospecto"));
    }

    [Fact]
    public async Task RF_NUC_13_sin_el_modulo_activo_responde_403_y_al_reactivarlo_los_clientes_siguen_ahi()
    {
        var (direccion, ventas) = await ConComercial();
        Exigir(await Alta(ventas, Datos(RfcDePrueba.Moral())), HttpStatusCode.Created);

        await Modulo(direccion, false);
        var inactivo = await Leer<ProblemDetails>(await ventas.GetAsync(Ruta), HttpStatusCode.Forbidden);
        Exigir(await Alta(direccion, Datos(RfcDePrueba.Moral())), HttpStatusCode.Forbidden);
        await Modulo(direccion, true);

        Assert.Equal(
            "El módulo Comercial no está activo en esta empresa. Pide a Dirección que lo active en Configuración › Módulos.",
            inactivo.Detail);
        Assert.Single(await Listar(ventas));
    }

    [Fact]
    public async Task RF_NUC_03_ver_clientes_no_permite_cambiarlos()
    {
        var (direccion, persona) = await ConSesion(fabrica);
        await Modulo(direccion, true);
        await using (var db = Contexto(persona.EmpresaId))
        {
            var funcion = db.Funciones.Single(f => f.Plantilla == Plantilla.Ventas);
            db.PermisosDeFuncion.Add(
                AjusteDePermiso.Crear(funcion.Id, Permiso.De(PermisoComercial.AdministrarClientes), false));
            await db.SaveChangesAsync();
        }

        var lector = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(
            lector, await AgregarPersona(persona.EmpresaId, Contrasena, Plantilla.Ventas), Contrasena));

        var permisos = (await Leer<SesionDto>(await lector.GetAsync(Sesion))).Permisos;
        Assert.Contains(Permiso.De(PermisoComercial.VerClientes), permisos);
        Assert.DoesNotContain(Permiso.De(PermisoComercial.AdministrarClientes), permisos);
        Assert.Empty(await Listar(lector));
        Exigir(await Alta(lector, Datos(RfcDePrueba.Moral())), HttpStatusCode.Forbidden);
        Exigir(await lector.PostAsync($"{Ruta}/{Guid.NewGuid()}/desactivar", null), HttpStatusCode.Forbidden);
        var id = Guid.NewGuid();
        Exigir(await lector.GetAsync($"{Ruta}/{id}/direcciones"), HttpStatusCode.NotFound);
        Exigir(await lector.PostAsJsonAsync($"{Ruta}/{id}/direcciones", Bodega(), Json), HttpStatusCode.Forbidden);
        Exigir(
            await lector.PutAsJsonAsync($"{Ruta}/{id}/direcciones/{id}", Bodega(), Json), HttpStatusCode.Forbidden);
        Exigir(await lector.PostAsync($"{Ruta}/{id}/direcciones/{id}/predeterminar", null), HttpStatusCode.Forbidden);
        Exigir(await lector.PostAsync($"{Ruta}/{id}/direcciones/{id}/desactivar", null), HttpStatusCode.Forbidden);
    }

    private static DireccionDeClienteCapturada Bodega(string nombre = "Bodega") =>
        new(nombre, Domicilio, "Portón azul", "Ana", "8112345678", true, false);

    [Fact]
    public async Task RF_COM_07_ventas_agrega_edita_predetermina_y_da_de_baja_direcciones()
    {
        var (direccion, ventas) = await ConComercial();
        var cliente = await Leer<ClienteDto>(await Alta(ventas, Datos(RfcDePrueba.Moral())), HttpStatusCode.Created);
        var ruta = $"{Ruta}/{cliente.Id}/direcciones";

        var bodega = await Leer<DireccionDeClienteDto>(
            await ventas.PostAsJsonAsync(ruta, Bodega(), Json), HttpStatusCode.Created);
        var obra = await Leer<DireccionDeClienteDto>(
            await ventas.PostAsJsonAsync(ruta, Bodega("Obra") with { ParaServicio = true }, Json),
            HttpStatusCode.Created);
        Assert.Equal(
            new DireccionDeClienteDto(bodega.Id, "Bodega", Monterrey, "Portón azul", "Ana", "8112345678", true, false, true),
            bodega);
        Assert.False(obra.Predeterminada);

        var editada = await Leer<DireccionDeClienteDto>(
            await ventas.PutAsJsonAsync($"{ruta}/{obra.Id}", Bodega("Obra norte"), Json));
        Assert.Equal(("Obra norte", false), (editada.Nombre, editada.ParaServicio));
        Exigir(await ventas.PostAsync($"{ruta}/{obra.Id}/predeterminar", null), HttpStatusCode.NoContent);
        Assert.Equal(
            [(obra.Id, true), (bodega.Id, false)],
            (await Leer<List<DireccionDeClienteDto>>(await ventas.GetAsync(ruta))).Select(d => (d.Id, d.Predeterminada)));

        Exigir(await ventas.PostAsync($"{ruta}/{obra.Id}/desactivar", null), HttpStatusCode.NoContent);
        var restantes = await Leer<List<DireccionDeClienteDto>>(await ventas.GetAsync(ruta));
        Assert.Equal([(bodega.Id, true)], restantes.Select(d => (d.Id, d.Predeterminada)));
        var otraVez = await Leer<ProblemDetails>(
            await ventas.PostAsync($"{ruta}/{obra.Id}/desactivar", null), HttpStatusCode.NotFound);
        Assert.Equal("La dirección no existe.", otraVez.Detail);

        var registros = await Leer<Pagina<RegistroDeBitacoraDto>>(await direccion.GetAsync("/api/v1/nucleo/bitacora"));
        // La baja y el cambio de predeterminada van en la misma transacción: su orden entre sí no está definido.
        Assert.Equal(
            [
                "direccion_de_cliente.creada", "direccion_de_cliente.creada", "direccion_de_cliente.desactivada",
                "direccion_de_cliente.editada", "direccion_de_cliente.predeterminada", "direccion_de_cliente.predeterminada",
            ],
            registros.Elementos.Where(r => r.Entidad == "direccion_de_cliente").Select(r => r.Accion).Order());
    }

    [Fact]
    public async Task RF_COM_07_una_direccion_invalida_es_400_dentro_de_direccion()
    {
        var (_, ventas) = await ConComercial();
        var cliente = await Leer<ClienteDto>(await Alta(ventas, Datos(RfcDePrueba.Moral())), HttpStatusCode.Created);

        var error = await Leer<ValidationProblemDetails>(
            await ventas.PostAsJsonAsync(
                $"{Ruta}/{cliente.Id}/direcciones",
                new { nombre = "Bodega", direccion = new { calle = "Juárez", codigoPostal = "99999" }, paraEntrega = true },
                Json),
            HttpStatusCode.BadRequest);
        var sinCliente = await Leer<ProblemDetails>(
            await ventas.PostAsJsonAsync($"{Ruta}/{Guid.NewGuid()}/direcciones", Bodega(), Json), HttpStatusCode.NotFound);

        Assert.Equal(
            ["direccion.codigoPostal", "direccion.colonia", "direccion.municipio", "direccion.numeroExterior"],
            error.Errors.Keys.Order());
        Assert.Equal(
            ["El código postal 99999 no está vigente en el catálogo del SAT."], error.Errors["direccion.codigoPostal"]);
        Assert.Equal("El cliente no existe.", sinCliente.Detail);
    }

    [Fact]
    public void Los_demas_modulos_pueden_consultar_los_clientes()
    {
        using var alcance = fabrica.Services.CreateScope();

        Assert.IsType<ConsultaClientes>(alcance.ServiceProvider.GetRequiredService<IConsultaClientes>());
    }
}
