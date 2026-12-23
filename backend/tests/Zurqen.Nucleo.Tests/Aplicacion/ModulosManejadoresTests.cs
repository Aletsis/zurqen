using System.Text.Json;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Modulos;
using Zurqen.Nucleo.Contratos.Modulos;
using Zurqen.Nucleo.Dominio.Modulos;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>
/// RF-NUC-13: listar los módulos con su estado y activarlos o desactivarlos con sus dependencias, en la bitácora
/// (RF-NUC-05). RF-NUC-16: solo se activa lo que el plan incluye.
/// </summary>
public sealed class ModulosManejadoresTests
{
    private static readonly DateTimeOffset Ahora = new(2027, 1, 4, 16, 0, 0, TimeSpan.Zero);

    private readonly ReglasDeModulos reglas = new(
    [
        new ManifiestoDeModulo("nucleo", "Núcleo", "Empresas y permisos.", true, [], []),
        new ManifiestoDeModulo("comercial", "Comercial", "Clientes y cotizaciones.", false, [], []),
        new ManifiestoDeModulo("facturacion", "Facturación", "CFDI 4.0.", false, ["comercial"], []),
    ]);

    private readonly ModulosDeEmpresaEnMemoria modulos = new();
    private readonly ContratadosFalsos contratados = new();
    private readonly BitacoraEnMemoria bitacora = new();
    private readonly Guid usuarioId = Guid.CreateVersion7();
    private readonly List<IRevisionAlDesactivar> revisiones = [];
    private UnidadDeTrabajoFalsa unidad = new();

    private CambiarModuloManejador Cambiar() => new(
        reglas, modulos, contratados, revisiones, new ContextoFijo(Guid.CreateVersion7(), usuarioId), bitacora, unidad,
        new RelojFalso(Ahora));

    private Task<Resultado<IReadOnlyList<ModuloDto>>> CambiarAsync(string clave, bool? activo) =>
        Cambiar().ManejarAsync(new CambiarModulo(clave, activo), default);

    private void Guardado(string clave, bool activo)
    {
        var modulo = ModuloDeEmpresa.Activar(clave, Ahora.AddDays(-1), null);
        if (!activo)
        {
            modulo.Desactivar(Ahora.AddDays(-1), null);
        }

        modulos.Agregar(modulo);
    }

    private static IEnumerable<string> Activos(IReadOnlyList<ModuloDto> lista) =>
        lista.Where(m => m.Activo).Select(m => m.Clave);

    [Fact]
    public async Task Listar_regresa_cada_modulo_con_su_estado_dependencias_y_plan()
    {
        contratados.Excluidos.Add("facturacion");

        var lista = (await new ListarModulosManejador(reglas, new ModulosActivosFijos("nucleo", "comercial"), contratados)
            .ManejarAsync(new ListarModulos(), default)).Valor;

        Assert.Equal(
            [
                new ModuloDto("nucleo", "Núcleo", "Empresas y permisos.", true, true, [], true),
                new ModuloDto("comercial", "Comercial", "Clientes y cotizaciones.", false, true, [], true),
                new ModuloDto("facturacion", "Facturación", "CFDI 4.0.", false, false, ["comercial"], false),
            ],
            lista,
            new ComparadorDeModulos());
    }

    [Fact]
    public async Task Activar_por_primera_vez_crea_la_fila_y_queda_en_la_bitacora()
    {
        var lista = (await CambiarAsync("comercial", true)).Valor;

        Assert.Equal(["nucleo", "comercial"], Activos(lista));
        var modulo = Assert.Single(modulos.Guardados);
        Assert.Equal(("comercial", true, Ahora, (Guid?)usuarioId), (modulo.Clave, modulo.Activo, modulo.ActivadoEn, modulo.ActivadoPor));
        Assert.Equal(1, modulos.Bloqueos);
        Assert.Equal(1, unidad.Guardados);
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal(("modulo.activado", "modulo", (Guid?)modulo.Id), (registro.Accion, registro.Entidad, registro.EntidadId));
        Assert.Equal(new ModuloEnBitacora("comercial", "Comercial", false), Leer(registro.Antes));
        Assert.Equal(new ModuloEnBitacora("comercial", "Comercial", true), Leer(registro.Despues));
    }

    [Fact]
    public async Task Desactivar_marca_la_fila_sin_borrarla()
    {
        Guardado("comercial", true);

        var lista = (await CambiarAsync("comercial", false)).Valor;

        Assert.Equal(["nucleo"], Activos(lista));
        var modulo = Assert.Single(modulos.Guardados);
        Assert.False(modulo.Activo);
        Assert.Equal((Ahora, (Guid?)usuarioId), (modulo.DesactivadoEn, modulo.DesactivadoPor));
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal("modulo.desactivado", registro.Accion);
        Assert.Equal(new ModuloEnBitacora("comercial", "Comercial", true), Leer(registro.Antes));
        Assert.Equal(new ModuloEnBitacora("comercial", "Comercial", false), Leer(registro.Despues));
    }

    private sealed class RevisionFija(string modulo, string? motivo) : IRevisionAlDesactivar
    {
        public string Modulo => modulo;

        public Task<string?> MotivoAsync(CancellationToken ct) => Task.FromResult(motivo);
    }

    [Fact]
    public async Task Con_trabajo_a_medias_no_se_desactiva_y_se_dice_por_que()
    {
        Guardado("comercial", true);
        revisiones.AddRange([new RevisionFija("comercial", null), new RevisionFija("comercial", "Faltan 2 envíos.")]);

        var error = (await CambiarAsync("comercial", false)).Error;

        Assert.Equal(new ErrorDeRegla("Faltan 2 envíos."), error);
        Assert.True(Assert.Single(modulos.Guardados).Activo);
        Assert.Equal((0, 0), (unidad.Guardados, bitacora.Registros.Count));
    }

    [Fact]
    public async Task El_trabajo_a_medias_de_otro_modulo_o_al_activar_no_importa()
    {
        Guardado("comercial", true);
        revisiones.AddRange([new RevisionFija("facturacion", "Hay facturas."), new RevisionFija("comercial", null)]);

        Assert.True((await CambiarAsync("facturacion", true)).EsExito);
        modulos.Guardados.RemoveAll(m => m.Clave == "facturacion");
        Assert.True((await CambiarAsync("comercial", false)).EsExito);
    }

    [Fact]
    public async Task Reactivar_usa_la_misma_fila()
    {
        Guardado("comercial", false);

        var lista = (await CambiarAsync("comercial", true)).Valor;

        Assert.Equal(["nucleo", "comercial"], Activos(lista));
        var modulo = Assert.Single(modulos.Guardados);
        Assert.Equal((true, Ahora, (DateTimeOffset?)null), (modulo.Activo, modulo.ActivadoEn, modulo.DesactivadoEn));
        Assert.Equal("modulo.activado", Assert.Single(bitacora.Registros).Accion);
    }

    [Theory]
    [InlineData("comercial", true, true)]
    [InlineData("facturacion", false, false)]
    [InlineData("nucleo", true, false)]
    public async Task Pedir_el_estado_que_ya_tiene_no_cambia_nada(string clave, bool activo, bool guardado)
    {
        if (guardado)
        {
            Guardado(clave, activo);
        }

        var lista = (await CambiarAsync(clave, activo)).Valor;

        Assert.Equal(activo, lista.Single(m => m.Clave == clave).Activo);
        Assert.Empty(bitacora.Registros);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task Activar_sin_sus_dependencias_responde_422_y_no_guarda()
    {
        var error = (await CambiarAsync("facturacion", true)).Error;

        Assert.Equal(new ErrorDeRegla("Para activar Facturación primero activa: Comercial."), error);
        Assert.Empty(modulos.Guardados);
        Assert.Empty(bitacora.Registros);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task Desactivar_un_modulo_del_que_otro_activo_depende_responde_422()
    {
        Guardado("comercial", true);
        Guardado("facturacion", true);

        var error = (await CambiarAsync("comercial", false)).Error;

        Assert.Equal(new ErrorDeRegla("Para desactivar Comercial primero desactiva: Facturación."), error);
        Assert.All(modulos.Guardados, m => Assert.True(m.Activo));
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task Desactivar_un_modulo_base_responde_422()
    {
        var error = (await CambiarAsync("nucleo", false)).Error;

        Assert.Equal(new ErrorDeRegla("Núcleo es un módulo base: siempre está activo."), error);
        Assert.Empty(modulos.Guardados);
    }

    [Fact]
    public async Task Un_modulo_que_el_plan_no_incluye_no_se_activa_pero_si_se_desactiva()
    {
        contratados.Excluidos.Add("comercial");

        var error = (await CambiarAsync("comercial", true)).Error;

        Assert.Equal(
            new ErrorDeRegla("Tu plan no incluye este módulo. Agrégalo a tu plan para poder activarlo."), error);
        Assert.Equal(0, modulos.Bloqueos);

        Guardado("comercial", true);
        Assert.Equal(["nucleo"], Activos((await CambiarAsync("comercial", false)).Valor));
    }

    [Fact]
    public async Task Un_modulo_que_no_existe_responde_404()
    {
        var error = (await CambiarAsync("almacenes", true)).Error;

        Assert.Equal(new ErrorNoEncontrado("No existe el módulo almacenes."), error);
        Assert.Equal(0, modulos.Bloqueos);
    }

    [Fact]
    public async Task Sin_indicar_si_queda_activo_responde_400()
    {
        var error = Assert.IsType<ErrorDeValidacion>((await CambiarAsync("comercial", null)).Error);

        Assert.Equal(["Indica si el módulo queda activo."], error.Errores["activo"]);
        Assert.Equal(0, modulos.Bloqueos);
    }

    [Fact]
    public async Task Si_otra_persona_lo_cambio_al_mismo_tiempo_responde_409()
    {
        unidad = new UnidadDeTrabajoFalsa(new ErrorDeConflicto("El registro ya existe."));

        var error = (await CambiarAsync("comercial", true)).Error;

        Assert.Equal(
            new ErrorDeConflicto(
                "Otra persona cambió los módulos al mismo tiempo. Vuelve a cargarlos e inténtalo de nuevo."),
            error);
    }

    [Fact]
    public async Task Otro_error_al_guardar_se_regresa_tal_cual()
    {
        var falla = new ErrorDeRegla("Otra falla.");
        unidad = new UnidadDeTrabajoFalsa(falla);

        Assert.Same(falla, (await CambiarAsync("comercial", true)).Error);
    }

    [Fact]
    public async Task Los_modulos_activos_salen_de_las_filas_activas_y_se_leen_una_vez()
    {
        Guardado("facturacion", true);
        Guardado("comercial", false);
        var activos = new ModulosActivos(new ContextoFijo(Guid.CreateVersion7(), usuarioId), modulos, reglas);

        Assert.Equal(["nucleo", "facturacion"], await activos.ObtenerAsync(default));
        modulos.Guardados.Clear();
        Assert.Equal(["nucleo", "facturacion"], await activos.ObtenerAsync(default));
    }

    [Fact]
    public async Task Sin_empresa_activa_no_hay_modulos_activos()
    {
        Guardado("comercial", true);

        Assert.Empty(await new ModulosActivos(new ContextoFijo(null, usuarioId), modulos, reglas).ObtenerAsync(default));
    }

    [Fact]
    public async Task En_la_instalacion_dedicada_todos_los_modulos_estan_contratados()
    {
        Assert.True(await new TodosLosModulosContratados().IncluyeAsync("cualquiera", default));
    }

    private static ModuloEnBitacora Leer(string? json) =>
        JsonSerializer.Deserialize<ModuloEnBitacora>(json!, JsonSerializerOptions.Web)!;

    /// <summary>Los records con listas se comparan por referencia; aquí, por contenido.</summary>
    private sealed class ComparadorDeModulos : IEqualityComparer<ModuloDto>
    {
        public bool Equals(ModuloDto? x, ModuloDto? y) =>
            x! with { Dependencias = [] } == y! with { Dependencias = [] }
            && x.Dependencias.SequenceEqual(y.Dependencias);

        public int GetHashCode(ModuloDto obj) => obj.Clave.GetHashCode(StringComparison.Ordinal);
    }
}
