using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Fiscal.Aplicacion.Catalogos;
using Zurqen.Fiscal.Dominio.Catalogos;
using Zurqen.Fiscal.Tests.Soporte;
using static Zurqen.Fiscal.Tests.Soporte.BaseDePruebas;

namespace Zurqen.Fiscal.Tests.Aplicacion;

/// <summary>S2, D2: la consulta que usan el Núcleo y Comercial.</summary>
public sealed class CatalogosSatTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 17);

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task Una_clave_vacia_no_existe(string clave)
    {
        var consulta = new ConsultaEnMemoria();

        Assert.Null(await new CatalogosSat(consulta).ObtenerVigenteAsync(CatalogoSat.RegimenFiscal, clave, Hoy, default));
        Assert.Empty(await new CatalogosSat(consulta).ListarVigentesAsync(CatalogoSat.TasaOCuota, clave, Hoy, default));
        Assert.Null(consulta.Obtenida);
    }

    [Fact]
    public async Task Busca_la_clave_sin_espacios_y_regresa_la_primera_vigente()
    {
        var primera = ClaveDeCatalogo.Crear(CatalogoSat.TasaOCuota, Leida("0.080000", "IVA", identidad: "a"), DateTimeOffset.UnixEpoch);
        var segunda = ClaveDeCatalogo.Crear(CatalogoSat.TasaOCuota, Leida("0.080000", "IEPS", identidad: "b"), DateTimeOffset.UnixEpoch);
        var consulta = new ConsultaEnMemoria(primera, segunda);

        var clave = await new CatalogosSat(consulta).ObtenerVigenteAsync(CatalogoSat.TasaOCuota, " 0.080000 ", Hoy, default);

        Assert.Equal("IVA", clave!.Descripcion);
        Assert.Equal((CatalogoSat.TasaOCuota, "0.080000", Hoy), consulta.Obtenida);
    }

    [Fact]
    public async Task Lista_todas_las_filas_que_comparten_la_clave()
    {
        var iva = ClaveDeCatalogo.Crear(CatalogoSat.TasaOCuota, Leida("0.080000", "IVA", identidad: "a"), DateTimeOffset.UnixEpoch);
        var ieps = ClaveDeCatalogo.Crear(CatalogoSat.TasaOCuota, Leida("0.080000", "IEPS", identidad: "b"), DateTimeOffset.UnixEpoch);
        var consulta = new ConsultaEnMemoria(iva, ieps);

        var claves = await new CatalogosSat(consulta).ListarVigentesAsync(CatalogoSat.TasaOCuota, " 0.080000 ", Hoy, default);

        Assert.Equal(["IVA", "IEPS"], claves.Select(c => c.Descripcion));
        Assert.Equal((CatalogoSat.TasaOCuota, "0.080000", Hoy), consulta.Obtenida);
    }

    [Fact]
    public async Task Sin_filas_vigentes_es_null()
    {
        Assert.Null(await new CatalogosSat(new ConsultaEnMemoria())
            .ObtenerVigenteAsync(CatalogoSat.RegimenFiscal, "601", Hoy, default));
    }
}
