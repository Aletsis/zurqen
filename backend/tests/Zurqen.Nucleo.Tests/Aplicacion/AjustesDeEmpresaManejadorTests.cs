using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>RF-NUC-11 y RF-NUC-05: el ajuste "El número de empleado es obligatorio" y su registro en la bitácora.</summary>
public sealed class AjustesDeEmpresaManejadorTests
{
    private readonly Empresa empresa = Crear.Empresa();
    private readonly EmpresasEnMemoria empresas = new();
    private readonly BitacoraEnMemoria bitacora = new();
    private UnidadDeTrabajoFalsa unidad = new();

    public AjustesDeEmpresaManejadorTests() => empresas.Agregar(empresa);

    private CambiarNumeroDeEmpleadoObligatorioManejador Manejador(Guid? empresaId = null) =>
        new(new ContextoFijo(empresaId ?? empresa.Id, Guid.CreateVersion7()), empresas, bitacora, unidad);

    [Fact]
    public async Task Encenderlo_lo_guarda_y_lo_registra_con_antes_y_despues()
    {
        var ajustes = (await Manejador().ManejarAsync(new CambiarNumeroDeEmpleadoObligatorio(true), default)).Valor;

        Assert.Equal(new AjustesDeEmpresaDto(true), ajustes);
        Assert.True(empresa.NumeroDeEmpleadoObligatorio);
        Assert.Equal(1, unidad.Guardados);
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal(
            ("empresa.ajustes-cambiados", "empresa", (Guid?)empresa.Id),
            (registro.Accion, registro.Entidad, registro.EntidadId));
        Assert.Equal("""{"numeroDeEmpleadoObligatorio":false}""", registro.Antes);
        Assert.Equal("""{"numeroDeEmpleadoObligatorio":true}""", registro.Despues);
    }

    [Fact]
    public async Task Apagarlo_tambien_se_registra()
    {
        empresa.ExigirNumeroDeEmpleado(true);

        var ajustes = (await Manejador().ManejarAsync(new CambiarNumeroDeEmpleadoObligatorio(false), default)).Valor;

        Assert.False(ajustes.NumeroDeEmpleadoObligatorio);
        Assert.Equal("""{"numeroDeEmpleadoObligatorio":false}""", Assert.Single(bitacora.Registros).Despues);
    }

    [Fact]
    public async Task Sin_cambio_no_guarda_ni_registra()
    {
        var ajustes = (await Manejador().ManejarAsync(new CambiarNumeroDeEmpleadoObligatorio(false), default)).Valor;

        Assert.False(ajustes.NumeroDeEmpleadoObligatorio);
        Assert.Equal(0, unidad.Guardados);
        Assert.Empty(bitacora.Registros);
    }

    [Fact]
    public async Task Sin_valor_es_un_error_de_validacion()
    {
        var error = Assert.IsType<ErrorDeValidacion>(
            (await Manejador().ManejarAsync(new CambiarNumeroDeEmpleadoObligatorio(null), default)).Error);

        Assert.Equal(["Indica si el número de empleado es obligatorio."], error.Errores["obligatorio"]);
        Assert.False(empresa.NumeroDeEmpleadoObligatorio);
    }

    [Fact]
    public async Task Un_error_al_guardar_se_regresa_tal_cual()
    {
        var falla = new ErrorDeRegla("Falla inesperada.");
        unidad = new UnidadDeTrabajoFalsa(falla);

        var resultado = await Manejador().ManejarAsync(new CambiarNumeroDeEmpleadoObligatorio(true), default);

        Assert.Same(falla, resultado.Error);
    }

    [Fact]
    public async Task Sin_empresa_activa_o_sin_la_empresa_en_la_base_es_un_error_de_programacion()
    {
        var sinEmpresa = new CambiarNumeroDeEmpleadoObligatorioManejador(
            new ContextoFijo(null, Guid.CreateVersion7()), empresas, bitacora, unidad);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => sinEmpresa.ManejarAsync(new CambiarNumeroDeEmpleadoObligatorio(true), default));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Manejador(Guid.CreateVersion7()).ManejarAsync(new CambiarNumeroDeEmpleadoObligatorio(true), default));
    }
}
