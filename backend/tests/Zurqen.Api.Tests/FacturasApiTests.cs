using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Comercial.Aplicacion.Clientes;
using Zurqen.Comercial.Aplicacion.Productos;
using Zurqen.Comercial.Contratos.Permisos;
using Zurqen.Comercial.Dominio.Productos;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Facturacion.Aplicacion.Cfdi;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Aplicacion.Textos;
using Zurqen.Facturacion.Aplicacion.Timbrado;
using Zurqen.Facturacion.Contratos.Permisos;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Infraestructura.Datos;
using Zurqen.Fiscal.Aplicacion.Catalogos;
using Zurqen.Fiscal.Dominio.Catalogos;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Aplicacion.Modulos;
using Zurqen.Nucleo.Aplicacion.Series;
using Zurqen.Nucleo.Aplicacion.Sucursales;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;
using Zurqen.Nucleo.Tests.Soporte;
using static Zurqen.Api.Tests.Sesiones;

namespace Zurqen.Api.Tests;

/// <summary>
/// La API con los catálogos que necesita una factura: zurqen_test no tiene los del SAT. Se cambia la lectura de Fiscal, no sus
/// reglas.
/// </summary>
public sealed class FabricaDeFacturas : ZurqenApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(s => s.AddScoped<IConsultaDeCatalogos, Catalogos>());
    }

    private sealed class Catalogos : IConsultaDeCatalogos
    {
        private static readonly (CatalogoSat Catalogo, string Clave)[] Claves =
        [
            (CatalogoSat.RegimenFiscal, "601"), (CatalogoSat.UsoCfdi, "G03"), (CatalogoSat.CodigoPostal, "64000"),
            (CatalogoSat.ClaveProdServ, "43211503"), (CatalogoSat.ClaveUnidad, "H87"), (CatalogoSat.ObjetoImp, "02"),
            (CatalogoSat.TasaOCuota, "0.160000"), (CatalogoSat.MetodoPago, "PUE"), (CatalogoSat.MetodoPago, "PPD"),
            (CatalogoSat.FormaPago, "03"), (CatalogoSat.FormaPago, "99"),
            (CatalogoSat.CodigoPostal, "22000"), (CatalogoSat.CodigoPostal, "77500"),
        ];

        public Task<IReadOnlyList<ClaveDeCatalogo>> ObtenerVigentesAsync(
            CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct) =>
            Filas(c => c == (catalogo, clave));

        public Task<IReadOnlyList<ClaveDeCatalogo>> ListarAsync(
            CatalogoSat catalogo,
            IReadOnlyList<string> palabras,
            DateOnly? vigentesAl,
            SolicitudDePagina pagina,
            CancellationToken ct) => Filas(c => c.Catalogo == catalogo);

        public Task<IReadOnlyList<ClaveDeCatalogo>> SugerirAsync(
            CatalogoSat catalogo, string texto, DateOnly vigentesAl, int maximo, CancellationToken ct) =>
            throw new NotSupportedException();

        /// <summary>Todas llevan los atributos de una persona moral y de un IVA trasladado: cada regla lee los suyos.</summary>
        private static Task<IReadOnlyList<ClaveDeCatalogo>> Filas(Func<(CatalogoSat Catalogo, string Clave), bool> filtro) =>
            Task.FromResult<IReadOnlyList<ClaveDeCatalogo>>(
            [
                .. Claves.Where(filtro).Select(c => ClaveDeCatalogo.Crear(
                    c.Catalogo,
                    new ClaveLeida(c.Clave, c.Clave, "De prueba", c.Clave, new DateOnly(2022, 1, 1), null, new Dictionary<string, string>(Horario(c.Clave))
                    {
                        ["moral"] = "true",
                        ["fisica"] = "false",
                        ["regimenesReceptor"] = "601",
                        ["impuesto"] = "IVA",
                        ["factor"] = "Tasa",
                        ["traslado"] = "true",
                        ["maximo"] = "0.160000",
                    }),
                    DateTimeOffset.UnixEpoch)),
            ]);

        /// <summary>Los de Tijuana, Cancún y, para lo demás, el centro.</summary>
        private static Dictionary<string, string> Horario(string clave) => clave switch
        {
            "22000" => new()
            {
                ["veranoMes"] = "Marzo",
                ["veranoDia"] = "Segundo domingo",
                ["veranoHora"] = "02:00",
                ["veranoDiferencia"] = "-7",
                ["inviernoMes"] = "Noviembre",
                ["inviernoDia"] = "Primer domingo",
                ["inviernoHora"] = "02:00",
                ["inviernoDiferencia"] = "-8",
            },
            "77500" => new() { ["veranoDiferencia"] = "-5", ["inviernoDiferencia"] = "-5" },
            _ => new() { ["veranoDiferencia"] = "-6", ["inviernoDiferencia"] = "-6" },
        };
    }
}

/// <summary>RF-FAC-01 y RF-NUC-13 de punta a punta: los borradores de factura de la empresa activa.</summary>
public sealed class FacturasApiTests(FabricaDeFacturas fabrica) : IClassFixture<FabricaDeFacturas>
{
    private const string Ruta = "/api/v1/facturacion/facturas";
    private const string Contrasena = "contraseña de prueba larga";

    private static async Task<T> Leer<T>(HttpResponseMessage respuesta, HttpStatusCode esperado = HttpStatusCode.OK)
    {
        Exigir(respuesta, esperado);
        return (await respuesta.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static async Task Activar(HttpClient direccion, string modulo) => Exigir(
        await direccion.PutAsJsonAsync($"/api/v1/nucleo/modulos/{modulo}", new EstadoDeModulo(true), Json), HttpStatusCode.OK);

    /// <summary>Una empresa con Facturación activo, una serie, un cliente y una laptop, y la captura de una factura con ellos.</summary>
    private async Task<(HttpClient Direccion, Guid EmpresaId, FacturaCapturada Captura)> ConFacturacion()
    {
        var (direccion, persona) = await ConSesion(fabrica);
        await Activar(direccion, "comercial");
        await Activar(direccion, "facturacion");
        var matriz = await MatrizDe(direccion);
        var serie = await Leer<SerieDto>(
            await direccion.PostAsJsonAsync(
                "/api/v1/nucleo/series", new CrearSerie(matriz, TipoDocumento.Factura, "F"), Json),
            HttpStatusCode.Created);
        var cliente = await Leer<ClienteDto>(
            await direccion.PostAsJsonAsync(
                "/api/v1/comercial/clientes",
                new CrearCliente(
                    "Aceros",
                    new DatosFiscalesCapturados(
                        RfcDePrueba.Moral(),
                        "ACEROS DEL NORTE",
                        "601",
                        "G03",
                        new DireccionCapturada("Av. Constitución", "100", null, "Centro", "64000", "Monterrey")),
                    null,
                    null),
                Json),
            HttpStatusCode.Created);
        var producto = await Leer<ProductoDto>(
            await direccion.PostAsJsonAsync(
                "/api/v1/comercial/productos",
                new ProductoCapturado("Laptop", "LAP-01", "43211503", "H87", "1000", "02", IvaPorDefecto.Tasa16),
                Json),
            HttpStatusCode.Created);
        return (
            direccion,
            persona.EmpresaId,
            new FacturaCapturada(
                matriz, serie.Id, cliente.Id, "G03", "PUE", "03", null, [new PartidaCapturada(producto.Id, "2", null)]));
    }

    /// <summary>Alguien de Administración sin los permisos indicados.</summary>
    private async Task<HttpClient> Administracion(Guid empresaId, params Permiso[] sin)
    {
        await using (var db = Contexto(empresaId))
        {
            var funcion = db.Funciones.Single(f => f.Plantilla == Plantilla.Administracion);
            db.PermisosDeFuncion.AddRange(sin.Select(p => AjusteDePermiso.Crear(funcion.Id, p, false)));
            await db.SaveChangesAsync();
        }

        var cliente = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(
            cliente, await AgregarPersona(empresaId, Contrasena, Plantilla.Administracion), Contrasena));
        return cliente;
    }

    private static Task<HttpResponseMessage> Alta(HttpClient cliente, FacturaCapturada datos) =>
        cliente.PostAsJsonAsync(Ruta, datos, Json);

    private static async Task<IReadOnlyList<FacturaDeListaDto>> Listar(HttpClient cliente, string consulta = "") =>
        (await Leer<Pagina<FacturaDeListaDto>>(await cliente.GetAsync(Ruta + consulta))).Elementos;

    [Fact]
    public async Task Se_captura_se_calcula_se_edita_y_se_elimina_un_borrador()
    {
        var (direccion, _, captura) = await ConFacturacion();

        var opciones = await Leer<IReadOnlyList<SucursalParaFacturarDto>>(await direccion.GetAsync($"{Ruta}/opciones"));
        var sucursal = Assert.Single(opciones);
        Assert.Equal((captura.SucursalId, "Matriz"), ((Guid?)sucursal.Id, sucursal.Nombre));
        Assert.Equal([new SerieParaFacturarDto(captura.SerieId!.Value, "F", true)], sucursal.Series);

        var calculada = await Leer<FacturaCalculadaDto>(
            await direccion.PostAsJsonAsync($"{Ruta}/calcular", new CalcularFactura(null, captura.Partidas), Json));
        Assert.Equal(["2000.00"], calculada.Importes);
        Assert.Equal("2320.00", calculada.Totales.Total);

        var respuesta = await Alta(direccion, captura);
        var creada = await Leer<FacturaDto>(respuesta, HttpStatusCode.Created);
        Assert.Equal($"{Ruta}/{creada.Id}", respuesta.Headers.Location?.ToString());
        Assert.Equal((EstadoDeFactura.Borrador, "2320.00"), (creada.Estado, creada.Totales.Total));
        // Todo lo demás está en orden con las reglas reales de Fiscal: solo faltan el CSD y el PAC.
        Assert.Equal(
            [
                "La empresa no tiene CSD. Súbelo en Configuración › CSD y e.firma.",
                "Falta configurar el PAC con el que se timbra. Hazlo en Configuración › PAC.",
            ],
            creada.Avisos);
        var leida = await Leer<FacturaDto>(await direccion.GetAsync($"{Ruta}/{creada.Id}"));
        // PostgreSQL guarda microsegundos y el reloj de Linux da décimas de microsegundo.
        Assert.Equal(creada.CreadaEn, leida.CreadaEn, TimeSpan.FromMicroseconds(1));
        Assert.Equivalent(creada with { CreadaEn = leida.CreadaEn }, leida, strict: true);
        Assert.Equal([creada.Id], (await Listar(direccion, "?buscar=áceros")).Select(f => f.Id));
        Assert.Empty(await Listar(direccion, "?buscar=papel"));

        var editada = await Leer<FacturaDto>(await direccion.PutAsJsonAsync(
            $"{Ruta}/{creada.Id}",
            captura with { MetodoPago = "PPD", Partidas = [captura.Partidas![0]! with { Cantidad = "1", ValorUnitario = "500" }] },
            Json));
        Assert.Equal(("PPD", "580.00"), (editada.MetodoPago, editada.Totales.Total));
        Assert.Contains(editada.Avisos, a => a.StartsWith("Una factura a crédito (PPD) lleva la forma de pago 99", StringComparison.Ordinal));

        Exigir(await direccion.DeleteAsync($"{Ruta}/{creada.Id}"), HttpStatusCode.NoContent);
        Assert.Empty(await Listar(direccion));
        var yaNo = await Leer<ProblemDetails>(await direccion.GetAsync($"{Ruta}/{creada.Id}"), HttpStatusCode.NotFound);
        Assert.Equal("La factura no existe.", yaNo.Detail);

        var registros = await Leer<Pagina<RegistroDeBitacoraDto>>(await direccion.GetAsync("/api/v1/nucleo/bitacora"));
        Assert.Equal(
            ["factura.eliminada", "factura.editada", "factura.creada"],
            registros.Elementos.Where(r => r.Entidad == "factura").Select(r => r.Accion));
    }

    [Fact]
    public async Task RF_FAC_14_y_15_la_factura_global_se_importa_se_guarda_y_se_edita()
    {
        const string ruta = "/api/v1/facturacion/facturas-globales";
        var (direccion, _, captura) = await ConFacturacion();
        MultipartFormDataContent Archivo(string csv) => new()
        {
            { new ByteArrayContent(Encoding.UTF8.GetBytes(csv)), "archivo", "ventas.csv" },
            { new StringContent(captura.SucursalId.ToString()!), "sucursalId" },
        };

        var leidas = await Leer<VentasDeArchivoDto>(
            await direccion.PostAsync($"{ruta}/leer-archivo", Archivo("Folio,Total,IVA\nT-1,116,16\nT-2,50,Exento\n")));
        Assert.Equal("166.00", leidas.Totales.Total);
        var datos = new FacturaGlobalCapturada(
            captura.SucursalId, captura.SerieId, Periodicidad.Mensual, 1, DateTime.Today.Year, "03", null,
            [.. leidas.Ventas.Select(v => new VentaCapturada(v.Folio, v.Total, v.Iva))]);
        Assert.Equal(
            "166.00",
            (await Leer<TotalesDto>(await direccion.PostAsJsonAsync($"{ruta}/calcular", new CalcularFacturaGlobal(datos.Ventas), Json))).Total);

        var respuesta = await direccion.PostAsJsonAsync(ruta, datos, Json);
        var creada = await Leer<FacturaDto>(respuesta, HttpStatusCode.Created);
        Assert.Equal($"{Ruta}/{creada.Id}", respuesta.Headers.Location?.ToString());
        Assert.Equal((Periodicidad.Mensual, 1), (creada.Global!.Periodicidad, creada.Global.Mes));
        Assert.Equal([creada.Id], (await Listar(direccion, "?buscar=publico")).Select(f => f.Id));

        var repetida = await Leer<ValidationProblemDetails>(
            await direccion.PostAsync($"{ruta}/leer-archivo", Archivo("Folio,Total,IVA\nT-2,50,16\n")), HttpStatusCode.BadRequest);
        Assert.Equal(["Fila 2: La venta T-2 ya está en otro borrador de factura global."], repetida.Errors["archivo"]);

        var editada = await Leer<FacturaDto>(
            await direccion.PutAsJsonAsync($"{ruta}/{creada.Id}", datos with { Ventas = [new("T-2", "60", IvaDeVenta.Tasa0)] }, Json));
        Assert.Equal([new VentaDto("T-2", "60.00", IvaDeVenta.Tasa0)], editada.Global!.Ventas);
        Exigir(await direccion.DeleteAsync($"{Ruta}/{creada.Id}"), HttpStatusCode.NoContent);
        Exigir(await direccion.PostAsJsonAsync(ruta, datos, Json), HttpStatusCode.Created);
    }

    [Fact]
    public async Task Los_montos_viajan_como_texto_y_los_errores_en_su_partida()
    {
        var (direccion, _, captura) = await ConFacturacion();

        var json = await Leer<JsonElement>(await Alta(direccion, captura), HttpStatusCode.Created);
        var invalida = await Leer<ValidationProblemDetails>(
            await Alta(direccion, captura with { MetodoPago = null, Partidas = [captura.Partidas![0]! with { Cantidad = "0" }] }),
            HttpStatusCode.BadRequest);

        Assert.Equal("Borrador", json.GetProperty("estado").GetString());
        Assert.Equal("1000.00", json.GetProperty("partidas")[0].GetProperty("valorUnitario").GetString());
        Assert.Equal(["metodoPago", "partidas.0.cantidad"], invalida.Errors.Keys.Order());
    }

    [Fact]
    public async Task RNF_SEG_02_otra_empresa_no_ve_ni_cambia_la_factura()
    {
        var (una, _, captura) = await ConFacturacion();
        var (otra, _, suya) = await ConFacturacion();
        var creada = await Leer<FacturaDto>(await Alta(una, captura), HttpStatusCode.Created);

        Assert.Empty(await Listar(otra));
        Exigir(await otra.GetAsync($"{Ruta}/{creada.Id}"), HttpStatusCode.NotFound);
        Exigir(await otra.PutAsJsonAsync($"{Ruta}/{creada.Id}", suya, Json), HttpStatusCode.NotFound);
        Exigir(await otra.DeleteAsync($"{Ruta}/{creada.Id}"), HttpStatusCode.NotFound);
        Exigir(await Timbrar(otra, creada.Id), HttpStatusCode.NotFound);
        // Ni facturar con el cliente, el producto, la sucursal o la serie de otra.
        var ajena = await Leer<ValidationProblemDetails>(await Alta(otra, captura), HttpStatusCode.BadRequest);
        Assert.Equal(["clienteId", "partidas.0.productoId", "serieId", "sucursalId"], ajena.Errors.Keys.Order());
    }

    private static Task<HttpResponseMessage> Timbrar(HttpClient cliente, Guid id, string? clave = "clave-1")
    {
        var peticion = new HttpRequestMessage(HttpMethod.Post, $"{Ruta}/{id}/timbrar");
        if (clave is not null)
        {
            peticion.Headers.Add("Idempotency-Key", clave);
        }

        return cliente.SendAsync(peticion);
    }

    private static async Task SubirCsd(HttpClient direccion)
    {
        var rfc = (await Leer<EmpresaDto>(await direccion.GetAsync("/api/v1/nucleo/empresa"))).Rfc;
        var csd = CertificadosDePrueba.Csd(rfc);
        Exigir(
            await direccion.PostAsync("/api/v1/nucleo/certificados/csd", new MultipartFormDataContent
            {
                { new ByteArrayContent(csd.Certificado), "certificado", "csd.cer" },
                { new ByteArrayContent(csd.Llave), "llave", "csd.key" },
                { new StringContent(csd.Contrasena), "contrasena" },
            }),
            HttpStatusCode.OK);
    }

    /// <summary>El XML que se le mandará al PAC.</summary>
    private static async Task<XDocument> Xml(Guid empresaId, Guid facturaId)
    {
        var empresa = new EmpresaActual();
        empresa.Establecer(empresaId);
        await using var db = new FacturacionDbContext(
            FacturacionDbContext.Opciones(ZurqenApiFactory.ConnectionString, empresa));
        return XDocument.Parse(Encoding.UTF8.GetString((await db.Comprobantes.SingleAsync(c => c.FacturaId == facturaId)).Xml));
    }

    private static string Atributo(XDocument xml, string nombre) => xml.Root!.Attribute(nombre)!.Value;

    [Fact]
    public async Task RF_FAC_02_se_emite_con_folio_y_sellada_y_ya_no_se_cambia()
    {
        var (direccion, empresaId, captura) = await ConFacturacion();
        var creada = await Leer<FacturaDto>(await Alta(direccion, captura), HttpStatusCode.Created);

        await ConfigurarPac(direccion);
        var sinCsd = await Leer<ProblemDetails>(await Timbrar(direccion, creada.Id), HttpStatusCode.UnprocessableEntity);
        Assert.Equal("La empresa no tiene CSD. Súbelo en Configuración › CSD y e.firma.", sinCsd.Detail);
        await SubirCsd(direccion);
        var sinClave = await Leer<ValidationProblemDetails>(
            await Timbrar(direccion, creada.Id, null), HttpStatusCode.BadRequest);
        Assert.Equal(["Idempotency-Key"], sinClave.Errors.Keys);

        var emitida = await Leer<FacturaDto>(await Timbrar(direccion, creada.Id));

        // Los intentos anteriores no consumieron folio.
        Assert.Equal((EstadoDeFactura.PorTimbrar, "F1"), (emitida.Estado, emitida.Emision!.Folio));
        Assert.Empty(emitida.Avisos);
        Assert.Equal(["F1"], (await Listar(direccion, "?buscar=f1")).Select(f => f.Folio));
        var xml = await Xml(empresaId, creada.Id);
        Assert.Equal(
            ("F", "1", "2320.00", "64000"),
            (Atributo(xml, "Serie"), Atributo(xml, "Folio"), Atributo(xml, "Total"), Atributo(xml, "LugarExpedicion")));
        var cadena = fabrica.Services.GetRequiredService<IReglasDelXml>().CadenaOriginal(xml);
        using var certificado = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(Atributo(xml, "Certificado")));
        using var publica = certificado.GetRSAPublicKey()!;
        Assert.True(publica.VerifyData(
            Encoding.UTF8.GetBytes(cadena),
            Convert.FromBase64String(Atributo(xml, "Sello")),
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1));

        Exigir(await direccion.PutAsJsonAsync($"{Ruta}/{creada.Id}", captura, Json), HttpStatusCode.Conflict);
        Exigir(await direccion.DeleteAsync($"{Ruta}/{creada.Id}"), HttpStatusCode.Conflict);
        var otraClave = await Leer<ProblemDetails>(await Timbrar(direccion, creada.Id, "otra"), HttpStatusCode.Conflict);
        Assert.Equal("La factura ya se emitió con el folio F1 y no se puede cambiar.", otraClave.Detail);
        var registros = await Leer<Pagina<RegistroDeBitacoraDto>>(
            await direccion.GetAsync("/api/v1/nucleo/bitacora?accion=factura.emitida"));
        Assert.Equal("F1", Assert.Single(registros.Elementos).Despues!.Value.GetProperty("folio").GetString());
    }

    [Fact]
    public async Task RF_FAC_02_peticiones_a_la_vez_no_duplican_ni_saltan_folios()
    {
        var (direccion, _, captura) = await ConFacturacion();
        await SubirCsd(direccion);
        await ConfigurarPac(direccion);
        var facturas = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            facturas.Add((await Leer<FacturaDto>(await Alta(direccion, captura), HttpStatusCode.Created)).Id);
        }

        // Cada una se pide dos veces con la misma clave, todas a la vez.
        var emitidas = await Task.WhenAll(facturas.Concat(facturas).Select(async id =>
            await Leer<FacturaDto>(await Timbrar(direccion, id, $"clave-{id}"))));

        Assert.Equal(["F1", "F2", "F3"], emitidas.Select(f => f.Emision!.Folio).Distinct().Order());
        Assert.All(emitidas.GroupBy(f => f.Id), g => Assert.Single(g.Select(f => f.Emision).Distinct()));
    }

    [Theory]
    [InlineData("22000", "America/Tijuana")]
    [InlineData("77500", "America/Cancun")]
    public async Task RF_FAC_02_la_fecha_es_la_hora_de_la_sucursal(string codigoPostal, string zona)
    {
        var (direccion, empresaId, captura) = await ConFacturacion();
        await SubirCsd(direccion);
        await ConfigurarPac(direccion);
        var sucursal = await Leer<SucursalDto>(
            await direccion.PostAsJsonAsync(
                "/api/v1/nucleo/sucursales",
                new CrearSucursal(
                    "LEJOS", "Lejos", new DireccionCapturada("Av. Principal", "1", null, "Centro", codigoPostal, "Ciudad")),
                Json),
            HttpStatusCode.Created);
        var serie = await Leer<SerieDto>(
            await direccion.PostAsJsonAsync(
                "/api/v1/nucleo/series", new CrearSerie(sucursal.Id, TipoDocumento.Factura, "L"), Json),
            HttpStatusCode.Created);
        var creada = await Leer<FacturaDto>(
            await Alta(direccion, captura with { SucursalId = sucursal.Id, SerieId = serie.Id }), HttpStatusCode.Created);

        var emitida = await Leer<FacturaDto>(await Timbrar(direccion, creada.Id));

        var esperada = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(zona)).DateTime;
        Assert.Equal(esperada, emitida.Emision!.Fecha, TimeSpan.FromMinutes(1));
        var xml = await Xml(empresaId, creada.Id);
        Assert.Equal(codigoPostal, Atributo(xml, "LugarExpedicion"));
        Assert.Equal(emitida.Emision.Fecha.ToString("yyyy-MM-ddTHH:mm:ss"), Atributo(xml, "Fecha"));
    }

    private const string RutaDelPac = "/api/v1/facturacion/pac";

    private static PacCapturado Simulado(string? contrasena = "secreta-123") =>
        new()
        {
            Proveedor = "Simulado",
            Ambiente = AmbienteDelPac.Pruebas,
            Acceso = FormaDeAcceso.UsuarioYContrasena,
            Usuario = "ana",
            Secreto = contrasena,
        };

    private static async Task ConfigurarPac(HttpClient direccion, string contrasena = "secreta-123") =>
        Exigir(await direccion.PutAsJsonAsync(RutaDelPac, Simulado(contrasena), Json), HttpStatusCode.OK);

    /// <summary>Una vuelta del Worker en la empresa, con los servicios reales.</summary>
    private async Task Timbrado(Guid empresaId)
    {
        await using var alcance = fabrica.Services.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<EmpresaActual>().Establecer(empresaId);
        await alcance.ServiceProvider.GetRequiredService<TimbrarPendientes>().EjecutarAsync(default);
    }

    [Fact]
    public async Task RF_FAC_03_lo_emitido_lo_timbra_el_Worker_y_queda_con_su_folio_fiscal()
    {
        var (direccion, empresaId, captura) = await ConFacturacion();
        await SubirCsd(direccion);
        await ConfigurarPac(direccion);
        var creada = await Leer<FacturaDto>(await Alta(direccion, captura), HttpStatusCode.Created);
        var emitida = await Leer<FacturaDto>(await Timbrar(direccion, creada.Id));
        Assert.Equal((null, "PAC simulado"), (emitida.Timbre, emitida.Pac!.Nombre));
        Assert.NotNull(emitida.Seguimiento!.ProximoIntentoEn);

        await Timbrado(empresaId);

        var timbrada = await Leer<FacturaDto>(await direccion.GetAsync($"{Ruta}/{creada.Id}"));
        Assert.Equal(EstadoDeFactura.Timbrada, timbrada.Estado);
        Assert.NotEqual(Guid.Empty, timbrada.Timbre!.Uuid);
        Assert.Null(timbrada.Seguimiento);
        var registros = await Leer<Pagina<RegistroDeBitacoraDto>>(
            await direccion.GetAsync("/api/v1/nucleo/bitacora?accion=factura.timbrada"));
        Assert.Equal(
            timbrada.Timbre.Uuid, Assert.Single(registros.Elementos).Despues!.Value.GetProperty("uuid").GetGuid());
    }

    [Fact]
    public async Task RF_FAC_13_los_textos_del_PDF_los_cambia_quien_tiene_el_permiso()
    {
        const string ruta = "/api/v1/facturacion/textos-del-pdf";
        var (direccion, empresaId, _) = await ConFacturacion();
        var textos = await Leer<TextosDelPdfDto>(await direccion.GetAsync(ruta));
        Assert.Equal((true, false, null), (textos.MostrarObservaciones, textos.Fijo.Mostrar, textos.Fijo.Texto));

        var nuevos = textos with { Fijo = new(true, "Gracias") };
        Assert.Equal(nuevos, await Leer<TextosDelPdfDto>(await direccion.PutAsJsonAsync(ruta, nuevos, Json)));
        Assert.Equal(nuevos, await Leer<TextosDelPdfDto>(await direccion.GetAsync(ruta)));
        Exigir(await direccion.PutAsJsonAsync(ruta, nuevos with { Fijo = new(true, null) }, Json), HttpStatusCode.BadRequest);

        var sinPermiso = await Administracion(empresaId, Permiso.De(PermisoDeFacturacion.ConfigurarTextosDelPdf));
        Exigir(await sinPermiso.GetAsync(ruta), HttpStatusCode.Forbidden);
        Exigir(await sinPermiso.PutAsJsonAsync(ruta, nuevos, Json), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RF_FAC_06_se_descargan_el_XML_y_el_PDF_solo_de_una_timbrada_y_de_la_propia_empresa()
    {
        var (direccion, empresaId, captura) = await ConFacturacion();
        await SubirCsd(direccion);
        await ConfigurarPac(direccion);
        var creada = await Leer<FacturaDto>(await Alta(direccion, captura), HttpStatusCode.Created);
        Exigir(await direccion.GetAsync($"{Ruta}/{creada.Id}/xml"), HttpStatusCode.Conflict);
        Exigir(await direccion.GetAsync($"{Ruta}/{creada.Id}/pdf"), HttpStatusCode.Conflict);
        await Timbrar(direccion, creada.Id);
        await Timbrado(empresaId);
        var uuid = (await Leer<FacturaDto>(await direccion.GetAsync($"{Ruta}/{creada.Id}"))).Timbre!.Uuid;

        // Basta con ver facturas.
        var consulta = await Administracion(empresaId, Permiso.De(PermisoDeFacturacion.Timbrar));
        var xml = await consulta.GetAsync($"{Ruta}/{creada.Id}/xml");
        var pdf = await consulta.GetAsync($"{Ruta}/{creada.Id}/pdf");

        foreach (var (respuesta, extension) in new[] { (xml, "xml"), (pdf, "pdf") })
        {
            Exigir(respuesta, HttpStatusCode.OK);
            Assert.Equal($"application/{extension}", respuesta.Content.Headers.ContentType!.MediaType);
            Assert.Equal(
                $"F1_{uuid.ToString().ToUpperInvariant()}.{extension}", respuesta.Content.Headers.ContentDisposition!.FileName);
            Assert.True(respuesta.Headers.CacheControl!.NoStore && respuesta.Headers.CacheControl.Private);
            Assert.Equal(["nosniff"], respuesta.Headers.GetValues("X-Content-Type-Options"));
        }

        Assert.Contains(
            uuid.ToString().ToUpperInvariant(),
            XDocument.Parse(await xml.Content.ReadAsStringAsync()).ToString(), StringComparison.Ordinal);
        Assert.Equal("%PDF"u8.ToArray(), (await pdf.Content.ReadAsByteArrayAsync())[..4]);

        var (ajena, _, _) = await ConFacturacion();
        Exigir(await ajena.GetAsync($"{Ruta}/{creada.Id}/xml"), HttpStatusCode.NotFound);
        Exigir(await ajena.GetAsync($"{Ruta}/{creada.Id}/pdf"), HttpStatusCode.NotFound);
    }

    private static Task<HttpResponseMessage> Descartar(HttpClient cliente, Guid id, string? motivo) =>
        cliente.PostAsJsonAsync($"{Ruta}/{id}/descartar", new DescarteCapturado(motivo), Json);

    private static Task<HttpResponseMessage> DesactivarFacturacion(HttpClient direccion) =>
        direccion.PutAsJsonAsync("/api/v1/nucleo/modulos/facturacion", new EstadoDeModulo(false), Json);

    private static async Task<AvisosDeTimbradoDto> Avisos(HttpClient cliente) =>
        await Leer<AvisosDeTimbradoDto>(await cliente.GetAsync($"{Ruta}/avisos"));

    [Fact]
    public async Task RF_FAC_11_una_rechazada_se_corrige_se_timbra_con_su_folio_o_se_descarta()
    {
        var (direccion, empresaId, captura) = await ConFacturacion();
        await SubirCsd(direccion);
        await ConfigurarPac(direccion, "rechazar");
        var una = await Leer<FacturaDto>(await Alta(direccion, captura), HttpStatusCode.Created);
        var otra = await Leer<FacturaDto>(await Alta(direccion, captura), HttpStatusCode.Created);
        await Timbrar(direccion, una.Id);
        await Timbrar(direccion, otra.Id);
        await Timbrado(empresaId);

        Assert.Equal(2, (await Avisos(direccion)).PorAtender);
        Assert.Equal(["F2", "F1"], (await Listar(direccion, "?porAtender=true")).Select(f => f.Folio));
        var rechazada = await Leer<FacturaDto>(await direccion.GetAsync($"{Ruta}/{una.Id}"));
        Assert.Equal(
            (EstadoDeFactura.Rechazada, "CFDI40148", true),
            (rechazada.Estado, rechazada.Seguimiento!.Codigo, rechazada.PuedeCorregirse));
        Exigir(await direccion.PostAsync($"{Ruta}/{una.Id}/reintentar", null), HttpStatusCode.Conflict);

        await ConfigurarPac(direccion);
        Exigir(
            await direccion.PutAsJsonAsync($"{Ruta}/{una.Id}", captura with { Observaciones = "Corregida" }, Json), HttpStatusCode.OK);
        Exigir(await Timbrar(direccion, una.Id, "clave-2"), HttpStatusCode.OK);
        await Timbrado(empresaId);
        var timbrada = await Leer<FacturaDto>(await direccion.GetAsync($"{Ruta}/{una.Id}"));
        Assert.Equal((EstadoDeFactura.Timbrada, "F1"), (timbrada.Estado, timbrada.Emision!.Folio));

        Exigir(await Descartar(direccion, otra.Id, " "), HttpStatusCode.BadRequest);
        var descartada = await Leer<FacturaDto>(await Descartar(direccion, otra.Id, "Ya no la quiso."));
        Assert.Equal((EstadoDeFactura.Descartada, "Ya no la quiso."), (descartada.Estado, descartada.MotivoDeDescarte));
        Assert.Equal(0, (await Avisos(direccion)).PorAtender);
        Assert.Empty(await Listar(direccion, "?porAtender=true"));
    }

    [Fact]
    public async Task RF_FAC_04_sin_timbres_se_detiene_y_al_reintentar_sigue_y_mientras_no_se_desactiva_el_modulo()
    {
        var (direccion, empresaId, captura) = await ConFacturacion();
        await SubirCsd(direccion);
        await ConfigurarPac(direccion, "sin-timbres");
        var creada = await Leer<FacturaDto>(await Alta(direccion, captura), HttpStatusCode.Created);
        await Timbrar(direccion, creada.Id);
        await Timbrado(empresaId);

        var avisos = await Avisos(direccion);
        Assert.Equal((1, "La cuenta del PAC se quedó sin timbres."), (avisos.PorAtender, Assert.Single(avisos.Pausas)));
        var detenida = await Leer<FacturaDto>(await direccion.GetAsync($"{Ruta}/{creada.Id}"));
        Assert.Equal(avisos.Pausas[0], detenida.Seguimiento!.Pausa);
        var problema = await Leer<ProblemDetails>(
            await DesactivarFacturacion(direccion), HttpStatusCode.UnprocessableEntity);
        Assert.Equal(
            "Hay 1 factura que todavía espera respuesta del PAC. Desactiva Facturación cuando termine.", problema.Detail);

        var reintentada = await Leer<FacturaDto>(await direccion.PostAsync($"{Ruta}/{creada.Id}/reintentar", null));
        Assert.Null(reintentada.Seguimiento!.Pausa);
        await ConfigurarPac(direccion);
        await Timbrado(empresaId);
        Assert.Equal(
            EstadoDeFactura.Timbrada, (await Leer<FacturaDto>(await direccion.GetAsync($"{Ruta}/{creada.Id}"))).Estado);
        Exigir(await DesactivarFacturacion(direccion), HttpStatusCode.OK);
    }

    [Fact]
    public async Task RF_FAC_10_se_configura_el_PAC_y_sus_credenciales_no_vuelven_a_salir()
    {
        var (direccion, empresaId, _) = await ConFacturacion();
        var antes = await Leer<PacDto>(await direccion.GetAsync(RutaDelPac));
        Assert.Null(antes.Cuenta);
        Assert.Equal(
            [("Simulado", "PAC simulado", false), ("Facturama", "Facturama", true), ("SwSapien", "SW Sapien", false)],
            antes.Proveedores.Select(p => (p.Clave, p.Nombre, p.Sella)));
        // Facturama también timbra en producción, pero este servidor no lo habilita.
        Assert.All(antes.Proveedores, p => Assert.Equal([AmbienteDelPac.Pruebas], p.Ambientes));

        var malas = await Leer<PruebaDePacDto>(
            await direccion.PostAsJsonAsync($"{RutaDelPac}/probar", Simulado("credenciales-invalidas"), Json));
        Assert.Equal("El PAC no reconoce las credenciales de la empresa.", malas.Problema);
        var invalida = await Leer<ValidationProblemDetails>(
            await direccion.PutAsJsonAsync(RutaDelPac, Simulado(""), Json), HttpStatusCode.BadRequest);
        Assert.Equal(["secreto"], invalida.Errors.Keys);

        Exigir(await direccion.PutAsJsonAsync(RutaDelPac, Simulado(), Json), HttpStatusCode.OK);

        var guardado = await direccion.GetAsync(RutaDelPac);
        Assert.Equal("ana", (await Leer<PacDto>(guardado)).Cuenta!.Usuario);
        var bitacora = await (await direccion.GetAsync("/api/v1/nucleo/bitacora?accion=pac.configurado")).Content.ReadAsStringAsync();
        Assert.Contains("\"credencialesNuevas\":true", bitacora);
        Assert.DoesNotContain("secreta-123", bitacora + await guardado.Content.ReadAsStringAsync());
        // Vacía, prueba la guardada: el Worker la podrá abrir igual.
        Assert.Null((await Leer<PruebaDePacDto>(
            await direccion.PostAsJsonAsync($"{RutaDelPac}/probar", Simulado(null), Json))).Problema);

        var administracion = await Administracion(empresaId);
        Exigir(await administracion.GetAsync(RutaDelPac), HttpStatusCode.Forbidden);
        Exigir(await administracion.PutAsJsonAsync(RutaDelPac, Simulado(), Json), HttpStatusCode.Forbidden);
        Exigir(await administracion.PostAsJsonAsync($"{RutaDelPac}/probar", Simulado(), Json), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RF_NUC_13_sin_el_modulo_activo_responde_403()
    {
        var (direccion, _) = await ConSesion(fabrica);
        await Activar(direccion, "comercial");

        Exigir(await direccion.GetAsync(Ruta), HttpStatusCode.Forbidden);
        Exigir(await direccion.GetAsync($"{Ruta}/opciones"), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RF_NUC_03_ver_facturas_no_permite_capturarlas()
    {
        var (direccion, empresaId, captura) = await ConFacturacion();
        var creada = await Leer<FacturaDto>(await Alta(direccion, captura), HttpStatusCode.Created);
        var lector = await Administracion(empresaId, Permiso.De(PermisoDeFacturacion.Timbrar));

        Assert.Single(await Listar(lector));
        Exigir(await lector.GetAsync($"{Ruta}/{creada.Id}"), HttpStatusCode.OK);
        Exigir(await lector.GetAsync($"{Ruta}/opciones"), HttpStatusCode.Forbidden);
        Exigir(await Alta(lector, captura), HttpStatusCode.Forbidden);
        Exigir(
            await lector.PostAsJsonAsync($"{Ruta}/calcular", new CalcularFactura(null, captura.Partidas), Json),
            HttpStatusCode.Forbidden);
        // Ver los avisos sí; decidir sobre las facturas no.
        Assert.Equal(0, (await Avisos(lector)).PorAtender);
        Exigir(await Descartar(lector, creada.Id, "x"), HttpStatusCode.Forbidden);
        Exigir(await lector.PostAsync($"{Ruta}/{creada.Id}/reintentar", null), HttpStatusCode.Forbidden);
        Exigir(await lector.PutAsJsonAsync($"{Ruta}/{creada.Id}", captura, Json), HttpStatusCode.Forbidden);
        Exigir(await lector.DeleteAsync($"{Ruta}/{creada.Id}"), HttpStatusCode.Forbidden);
        Exigir(await Timbrar(lector, creada.Id), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RF_NUC_03_quien_timbra_sin_cambiar_precios_usa_el_del_catalogo()
    {
        var (_, empresaId, captura) = await ConFacturacion();
        var cajero = await Administracion(
            empresaId, Permiso.De(PermisoComercial.CambiarPrecios), Permiso.De(PermisoDeFacturacion.VerFacturas));

        var otroPrecio = await Leer<ValidationProblemDetails>(
            await Alta(cajero, captura with { Partidas = [captura.Partidas![0]! with { ValorUnitario = "1" }] }),
            HttpStatusCode.BadRequest);
        Exigir(await Alta(cajero, captura), HttpStatusCode.Created);

        Assert.Equal(["partidas.0.valorUnitario"], otroPrecio.Errors.Keys);
        // Timbrar incluye verlas.
        Assert.Single(await Listar(cajero));
    }
}
