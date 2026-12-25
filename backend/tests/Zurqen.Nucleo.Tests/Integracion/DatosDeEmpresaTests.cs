using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Infraestructura.Datos;
using Zurqen.Nucleo.Infraestructura.Empresas;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Integracion;

/// <summary>RF-NUC-06, RF-NUC-10 y RNF-SEG-02 contra PostgreSQL real, con el rol de la app.</summary>
public sealed class DatosDeEmpresaTests
{
    private static DatosFiscales Datos(string rfc) =>
        DatosFiscales.Crear(rfc, "EMPRESA NUEVA", "601", Crear.Capturada(), Claves.CodigoPostal("64000")).Valor;

    private static async Task<Resultado> Cambiar(Guid empresaId, string rfc)
    {
        await using var db = BaseDePruebas.Contexto(empresaId);
        var empresa = (await new EmpresasRepositorioEf(db).ObtenerParaCambiarAsync(empresaId, default))!;
        Assert.True(empresa.ActualizarDatosFiscales(Datos(rfc), Claves.Regimen601).Valor);
        return await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default);
    }

    [Fact]
    public async Task Los_datos_fiscales_y_el_logotipo_se_guardan_y_el_logotipo_se_reemplaza()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        var rfc = RfcDePrueba.Moral();

        Assert.True((await Cambiar(empresaId, rfc)).EsExito);
        foreach (var imagen in new[] { Imagenes.Png, Imagenes.Jpeg })
        {
            var logotipo = Logotipo.Crear(imagen).Valor;
            await using (var db = BaseDePruebas.Contexto(empresaId))
            {
                (await db.Empresas.SingleAsync()).CambiarLogotipo(logotipo);
                await db.SaveChangesAsync();
            }

            await using var lectura = BaseDePruebas.Contexto(empresaId);
            var guardada = (await new EmpresasRepositorioEf(lectura).ObtenerAsync(empresaId, default))!;
            Assert.Equal(rfc, guardada.Rfc.Valor);
            Assert.Equal(("EMPRESA NUEVA", "601", "64000"),
                (guardada.RazonSocial, guardada.RegimenFiscal, guardada.CodigoPostal));
            Assert.Equal(Crear.Direccion(), guardada.Domicilio);
            Assert.Equal(logotipo, guardada.Logotipo);
        }
    }

    [Fact]
    public async Task RF_FIS_03_y_05_la_marca_sin_retencion_y_el_estimulo_se_guardan()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        await using (var db = BaseDePruebas.Contexto(empresaId))
        {
            var empresa = await db.Empresas.SingleAsync();
            Assert.False(empresa.SinRetencionDeIsr);
            Assert.Equal(EstimuloFronterizo.Ninguno, empresa.EstimuloFronterizo);
            var fisica = DatosFiscales.Crear(
                "X" + RfcDePrueba.Moral(), "ANA LÓPEZ", "626", Crear.Capturada(), Claves.CodigoPostal("64000")).Valor;
            empresa.ActualizarDatosFiscales(fisica with { SinRetencionDeIsr = true, EstimuloFronterizo = EstimuloFronterizo.Sur }, Claves.Regimen626);
            await db.SaveChangesAsync();
        }

        await using var lectura = BaseDePruebas.Contexto(empresaId);
        var leida = await lectura.Empresas.SingleAsync();
        Assert.True(leida.SinRetencionDeIsr);
        Assert.Equal(EstimuloFronterizo.Sur, leida.EstimuloFronterizo);
    }

    [Fact]
    public async Task La_empresa_sin_domicilio_se_lee_solo_con_su_codigo_postal_y_la_base_no_admite_uno_a_medias()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        await using var db = BaseDePruebas.Contexto(empresaId);

        var guardada = await db.Empresas.AsNoTracking().SingleAsync();

        Assert.Equal(("06600", null), (guardada.CodigoPostal, guardada.Domicilio));
        FormattableString[] aMedias =
        [
            $"UPDATE nucleo.empresas SET domicilio_calle = 'x' WHERE id = {empresaId}",
            $"UPDATE nucleo.empresas SET domicilio_numero_interior = 'x' WHERE id = {empresaId}",
        ];
        foreach (var sql in aMedias)
        {
            var ex = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(sql));
            Assert.Equal("ck_empresas_domicilio_completo", ex.ConstraintName);
        }
    }

    [Fact]
    public async Task El_RFC_de_otra_empresa_es_un_conflicto_aunque_no_se_vea()
    {
        var una = await BaseDePruebas.CrearEmpresa();
        var otra = await BaseDePruebas.CrearEmpresa();
        var rfc = RfcDePrueba.Moral();
        Assert.True((await Cambiar(una, rfc)).EsExito);

        Assert.IsType<ErrorDeConflicto>((await Cambiar(otra, rfc)).Error);
    }

    [Fact]
    public async Task RNF_SEG_02_una_empresa_no_lee_ni_cambia_los_datos_de_otra()
    {
        var una = await BaseDePruebas.CrearEmpresa();
        var otra = await BaseDePruebas.CrearEmpresa();

        await using var db = BaseDePruebas.Contexto(una);
        var repositorio = new EmpresasRepositorioEf(db);

        Assert.Null(await repositorio.ObtenerAsync(otra, default));
        Assert.Null(await repositorio.ObtenerParaCambiarAsync(otra, default));
        Assert.Equal(0, await db.Empresas.Where(e => e.Id == otra)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.RazonSocial, "AJENA")));
    }
}
