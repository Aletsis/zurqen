using System.IO.Compression;
using System.Text;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Infraestructura.Archivos;
using Zurqen.Facturacion.Tests.Soporte;
using Zurqen.Fiscal.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Infraestructura;

/// <summary>RF-FAC-15: importar ventas de Excel o CSV, con archivos de verdad.</summary>
public sealed class LeerVentasDeArchivoTests
{
    private const string NoSeLee = "No se pudo leer el archivo. Guárdalo como Excel (.xlsx) o CSV y vuelve a subirlo.";
    private const string SinEncabezados = "La primera fila debe llevar los encabezados Folio, Total e IVA.";

    private readonly Escenario e = new();

    private Task<Resultado<VentasDeArchivoDto>> Leer(byte[] contenido, Guid? sucursalId = null, Guid? facturaId = null) =>
        new LeerVentasDeArchivoManejador(new LectorDeHojas(), e.PreparacionGlobal)
            .ManejarAsync(new LeerVentasDeArchivo(contenido, sucursalId, facturaId), default);

    private Task<Resultado<VentasDeArchivoDto>> Leer(string csv) => Leer(Encoding.UTF8.GetBytes(csv));

    private static byte[] Excel(params object?[][] filas)
    {
        var ruta = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.xlsx");
        try
        {
            LibroXlsx.Escribir(ruta, [("Ventas", filas), ("Otra", [["Nada"]])]);
            return File.ReadAllBytes(ruta);
        }
        finally
        {
            File.Delete(ruta);
        }
    }

    private static async Task<string[]> Errores(Task<Resultado<VentasDeArchivoDto>> lectura)
    {
        var (campo, mensajes) = Assert.Single(Assert.IsType<ErrorDeValidacion>((await lectura).Error).Errores);
        Assert.Equal("archivo", campo);
        return mensajes;
    }

    [Fact]
    public async Task Lee_un_libro_de_Excel_con_las_columnas_en_cualquier_orden()
    {
        var leidas = (await Leer(Excel(
            ["Fecha", " IVA ", "FOLIO", "Total"],
            [new DateTime(2026, 12, 1), 0.16, 1024d, 116.1],
            [null, null, null, null],
            [new DateTime(2026, 12, 2), 16d, "A-2", 1160d],
            [null, "8 %", "A-3", "$1,080.00"],
            [null, 0.08, "A-4", 0.1 + 0.2],
            [null, 0d, "A-5", 20d],
            [null, "exento", " A-6 ", 30.5]))).Valor;

        Assert.Equal(
            [
                new VentaDto("1024", "116.10", IvaDeVenta.Tasa16),
                new VentaDto("A-2", "1160.00", IvaDeVenta.Tasa16),
                new VentaDto("A-3", "1080.00", IvaDeVenta.Tasa8),
                new VentaDto("A-4", "0.30", IvaDeVenta.Tasa8),
                new VentaDto("A-5", "20.00", IvaDeVenta.Tasa0),
                new VentaDto("A-6", "30.50", IvaDeVenta.Exento),
            ],
            leidas.Ventas);
        Assert.Equal("2406.90", leidas.Totales.Total);
        Assert.Empty(e.Facturas.Guardadas);
    }

    [Theory]
    [InlineData("Folio,Total,IVA\nT-1,\"1,160.00\",16\nT-2,50,0\n")]
    [InlineData("\uFEFFFolio;Total;IVA\r\nT-1;1160.00;16%\r\nT-2;50;0\r\n")]
    [InlineData("folio\ttotal\tiva\nT-1\t$1160\t0.16\nT-2\t50\t0 %")]
    public async Task Lee_un_CSV_con_el_separador_que_traiga(string csv) =>
        Assert.Equal(
            [new VentaDto("T-1", "1160.00", IvaDeVenta.Tasa16), new VentaDto("T-2", "50.00", IvaDeVenta.Tasa0)], (await Leer(csv)).Valor.Ventas);

    [Fact]
    public async Task Lee_los_acentos_de_un_CSV_guardado_en_Windows() =>
        Assert.Equal("AÑO-1", Assert.Single((await Leer(Encoding.Latin1.GetBytes("Folio,Total,IVA\nAÑO-1,10,16\n"))).Valor.Ventas).Folio);

    [Fact]
    public async Task Dice_todas_las_filas_con_error_como_se_ven_en_el_archivo()
    {
        var mensajes = await Errores(Leer(Excel(
            ["Folio", "Total", "IVA"],
            ["T-1", 116d, 16d],
            [],
            [null, -5d, 11d],
            ["T-1", "abc", 16d],
            ["T-9", 1e15, "exento"],
            ["T-8", 10.123, 0d])));

        Assert.Equal(
            [
                "Fila 4: Escribe el folio de la venta, de hasta 100 caracteres.",
                "Fila 4: Elige el IVA que incluye la venta.",
                "Fila 4: El total debe ser mayor que cero, con hasta 12 enteros y 2 decimales.",
                "Fila 5: La venta T-1 está repetida con el mismo IVA. Déjala una sola vez.",
                "Fila 5: El total debe ser mayor que cero, con hasta 12 enteros y 2 decimales.",
                "Fila 6: El total debe ser mayor que cero, con hasta 12 enteros y 2 decimales.",
                "Fila 7: El total debe ser mayor que cero, con hasta 12 enteros y 2 decimales.",
            ],
            mensajes);
    }

    [Theory]
    [InlineData(50, 50)]
    [InlineData(53, 51)]
    public async Task Con_muchos_errores_dice_cuantos_faltan(int malas, int mensajes)
    {
        var dichos = await Errores(Leer("Folio,Total,IVA\n" + string.Concat(Enumerable.Range(1, malas).Select(i => $"T-{i},0,16\n"))));

        Assert.Equal(mensajes, dichos.Length);
        Assert.Equal(malas > 50 ? "Y 3 más." : "Fila 51: El total debe ser mayor que cero, con hasta 12 enteros y 2 decimales.", dichos[^1]);
    }

    [Fact]
    public async Task Admite_dos_mil_ventas_y_no_mas()
    {
        static string Csv(int ventas) => "Folio,Total,IVA\n" + string.Concat(Enumerable.Range(1, ventas).Select(i => $"T-{i},1,0\n"));

        Assert.Equal(2000, (await Leer(Csv(2000))).Valor.Ventas.Count);
        Assert.Equal(["Una factura global admite hasta 2,000 ventas. Repártelas en periodos más cortos."], await Errores(Leer(Csv(5000))));
    }

    [Fact]
    public async Task Con_la_sucursal_dice_que_ventas_ya_estan_en_otra_factura_global()
    {
        var csv = Encoding.UTF8.GetBytes("Folio,Total,IVA\nT-7,10,16\nT-1,10,16\n");
        var otra = (await e.CrearGlobalAsync(e.CapturaGlobal())).Valor;

        Assert.Equal(["Fila 3: La venta T-1 ya está en otro borrador de factura global."], await Errores(Leer(csv, e.Matriz.Id)));
        Assert.True((await Leer(csv)).EsExito);
        Assert.True((await Leer(csv, e.Matriz.Id, otra.Id)).EsExito);
    }

    [Theory]
    [InlineData("Folio,Importe,IVA\nT-1,1,16")]
    [InlineData("Ticket,Total,IVA\nT-1,1,16")]
    [InlineData("Folio,Total\nT-1,1")]
    [InlineData("\n\n")]
    public async Task Sin_sus_encabezados_no_adivina(string csv) => Assert.Equal([SinEncabezados], await Errores(Leer(csv)));

    [Fact]
    public async Task Solo_con_encabezados_falta_una_venta() =>
        Assert.Equal(["Agrega al menos una venta."], await Errores(Leer("Folio,Total,IVA\n")));

    [Fact]
    public async Task Un_archivo_vacio_enorme_o_danado_se_rechaza()
    {
        const string tamano = "Elige un archivo de Excel o CSV de hasta 2 MB.";
        Assert.Equal([tamano], await Errores(Leer(Array.Empty<byte>())));
        Assert.Equal([tamano], await Errores(Leer(new byte[LeerVentasDeArchivoManejador.BytesMaximos + 1])));
        Assert.Equal([NoSeLee], await Errores(Leer([.. "PK"u8, 3, 4, 0, 0])));
        Assert.Equal([NoSeLee], await Errores(Leer([0xD0, 0xCF, 0x11, 0xE0, 0, 0])));
    }

    [Fact]
    public async Task Un_libro_que_crece_demasiado_al_abrirse_no_se_abre()
    {
        using var memoria = new MemoryStream();
        using (var zip = new ZipArchive(memoria, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var entrada = zip.CreateEntry("xl/sharedStrings.xml", CompressionLevel.SmallestSize).Open();
            var ceros = new byte[1024 * 1024];
            for (var i = 0; i < 51; i++)
            {
                entrada.Write(ceros);
            }
        }

        Assert.True(memoria.Length < LeerVentasDeArchivoManejador.BytesMaximos);
        Assert.Equal([NoSeLee], await Errores(Leer(memoria.ToArray())));
    }
}
