using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura.Cifrado;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Dominio.Certificados;
using Zurqen.Nucleo.Infraestructura.Certificados;
using Zurqen.Nucleo.Infraestructura.Datos;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Integracion;

/// <summary>
/// RF-NUC-07, RF-NUC-08 y RNF-SEG-02: los certificados de una empresa no se ven ni se cambian desde otra. Contra
/// PostgreSQL real con el rol de la app.
/// </summary>
public sealed class CertificadosTests
{
    private const string Rfc = "ABC010101AB1";
    private static readonly CifradorDeSobre Cifrador =
        new(LlavesMaestras.DeValor(Convert.ToBase64String(new byte[32]), "prueba"));

    private static Certificado Nuevo(ArchivosDePrueba archivos) => Certificado.Crear(
        CertificadoDelSat.Leer(archivos.Certificado).Valor,
        Cifrador.Cifrar(archivos.Llave, "llave"),
        Cifrador.Cifrar("secreta"u8, "contrasena"));

    private static async Task<Certificado> Guardar(Guid empresaId, ArchivosDePrueba archivos)
    {
        var nuevo = Nuevo(archivos);
        await using var db = BaseDePruebas.Contexto(empresaId);
        new CertificadosRepositorioEf(db).Agregar(nuevo);
        Assert.True((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default)).EsExito);
        return nuevo;
    }

    private static async Task<IReadOnlyList<Certificado>> Activos(Guid? empresaId)
    {
        await using var db = BaseDePruebas.Contexto(empresaId);
        return await new CertificadosRepositorioEf(db).ListarActivosAsync(default);
    }

    [Fact]
    public async Task Se_guarda_completo_y_se_puede_volver_a_abrir()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        var archivos = CertificadosDePrueba.Csd(Rfc);
        var guardado = await Guardar(empresaId, archivos);

        var leido = Assert.Single(await Activos(empresaId));

        Assert.Equal(
            (guardado.Id, empresaId, TipoDeCertificado.Csd, guardado.Numero, guardado.Rfc),
            (leido.Id, leido.EmpresaId, leido.Tipo, leido.Numero, leido.Rfc));
        Assert.Equal((guardado.VigenteDesde, guardado.VigenteHasta), (leido.VigenteDesde, leido.VigenteHasta));
        Assert.Equal(archivos.Certificado, leido.Contenido);
        Assert.Equal(archivos.Llave, Cifrador.Descifrar(leido.LlavePrivada, "llave"));
        Assert.Equal("secreta"u8, Cifrador.Descifrar(leido.Contrasena, "contrasena"));
    }

    [Fact]
    public async Task Cada_empresa_ve_solo_los_suyos()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var b = await BaseDePruebas.CrearEmpresa();
        var deA = await Guardar(a, CertificadosDePrueba.Csd(Rfc));
        await Guardar(b, CertificadosDePrueba.EFirma(Rfc));

        Assert.Equal(deA.Id, Assert.Single(await Activos(a)).Id);
        Assert.Empty(await Activos(null));
        await using var db = BaseDePruebas.Contexto(a);
        Assert.Null(await new CertificadosRepositorioEf(db)
            .ObtenerActivoParaCambiarAsync(TipoDeCertificado.EFirma, default));
        Assert.Equal(deA.Id, (await new CertificadosRepositorioEf(db)
            .ObtenerActivoParaCambiarAsync(TipoDeCertificado.Csd, default))!.Id);
    }

    [Fact]
    public async Task No_se_puede_guardar_ni_desactivar_el_de_otra_empresa()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var b = await BaseDePruebas.CrearEmpresa();
        var deB = await Guardar(b, CertificadosDePrueba.Csd(Rfc));
        var ajeno = Nuevo(CertificadosDePrueba.EFirma(Rfc));
        ajeno.AsignarEmpresa(b);

        await using var db = BaseDePruebas.Contexto(a);
        Assert.Equal(0, await db.Certificados.Where(c => c.Id == deB.Id)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.Activo, false)));
        db.Certificados.Add(ajeno);
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
        Assert.Single(await Activos(b));
    }

    [Fact]
    public async Task Un_certificado_no_se_edita_ni_se_borra()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        await Guardar(empresaId, CertificadosDePrueba.Csd(Rfc));
        await using var db = BaseDePruebas.Contexto(empresaId);

        var alEditar = await Assert.ThrowsAsync<PostgresException>(() => db.Certificados
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.Numero, "00000000000000000000")));
        var alBorrar = await Assert.ThrowsAsync<PostgresException>(() => db.Certificados.ExecuteDeleteAsync());

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, alEditar.SqlState);
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, alBorrar.SqlState);
    }

    [Fact]
    public async Task Reemplazar_deja_uno_activo_y_la_base_no_permite_dos()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        await Guardar(empresaId, CertificadosDePrueba.Csd(Rfc));
        var nuevo = Nuevo(CertificadosDePrueba.Csd(Rfc));

        await using (var db = BaseDePruebas.Contexto(empresaId))
        {
            var repositorio = new CertificadosRepositorioEf(db);
            await repositorio.BloquearAsync(default);
            (await repositorio.ObtenerActivoParaCambiarAsync(TipoDeCertificado.Csd, default))!.Reemplazar();
            repositorio.Agregar(nuevo);
            Assert.True((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default)).EsExito);
            Assert.Equal(2, await db.Certificados.CountAsync());
        }

        Assert.Equal(nuevo.Id, Assert.Single(await Activos(empresaId)).Id);
        await using var otro = BaseDePruebas.Contexto(empresaId);
        otro.Certificados.Add(Nuevo(CertificadosDePrueba.Csd(Rfc)));
        Assert.IsType<ErrorDeConflicto>((await new UnidadDeTrabajoEf(otro.Transaccion).GuardarCambiosAsync(default)).Error);
    }

    [Fact]
    public async Task Dos_altas_simultaneas_se_esperan()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        await using var primero = BaseDePruebas.Contexto(empresaId);
        await new CertificadosRepositorioEf(primero).BloquearAsync(default);

        await using var segundo = BaseDePruebas.Contexto(empresaId);
        await segundo.Database.BeginTransactionAsync();
        await segundo.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '200ms'");
        var ex = await Assert.ThrowsAsync<PostgresException>(
            () => new CertificadosRepositorioEf(segundo).BloquearAsync(default));

        Assert.Equal(PostgresErrorCodes.LockNotAvailable, ex.SqlState);
    }
}
