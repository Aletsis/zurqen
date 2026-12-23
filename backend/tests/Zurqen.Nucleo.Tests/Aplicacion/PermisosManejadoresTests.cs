using System.Text.Json;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Permisos;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>RF-NUC-03 y RF-NUC-05: consultar y cambiar los permisos de las funciones de la empresa.</summary>
public sealed class PermisosManejadoresTests
{
    private static readonly Permiso[] DeAdministracion =
        [PermisosDelNucleo.VerBitacora, PermisosDelNucleo.AdministrarSeries, PermisosDelNucleo.VerFacturas, PermisosDelNucleo.Timbrar, PermisosDelNucleo.Cancelar];

    private readonly FuncionesEnMemoria funciones = new();
    private readonly AjustesEnMemoria ajustes = new();
    private readonly BitacoraEnMemoria bitacora = new();
    private readonly Guid empresaId = Guid.CreateVersion7();
    private UnidadDeTrabajoFalsa unidad = new();

    public PermisosManejadoresTests() => funciones.DeSistema(empresaId);

    private Funcion Ventas => funciones.De(empresaId, Plantilla.Ventas);

    private Funcion Administracion => funciones.De(empresaId, Plantilla.Administracion);

    private Funcion Direccion => funciones.De(empresaId, Plantilla.Direccion);

    private readonly PermisosDisponiblesFijos disponibles = new();

    private CambiarPermisosManejador Cambiar() => new(funciones, ajustes, bitacora, unidad, disponibles);

    private static PermisosDeFuncion Pedir(Funcion funcion, bool segundoFactor, params Permiso[] permisos) =>
        new(funcion.Id, permisos, segundoFactor);

    private static FuncionConPermisosDto De(MatrizDePermisosDto matriz, Funcion funcion) =>
        matriz.Funciones.Single(f => f.Id == funcion.Id);

    private static IEnumerable<Permiso> Concedidos(FuncionConPermisosDto funcion) =>
        funcion.Permisos.Where(p => p.Concedido).Select(p => p.Permiso);

    [Fact]
    public async Task Obtener_regresa_el_catalogo_y_cada_funcion_con_su_plantilla_y_sus_candados()
    {
        ajustes.Agregar(AjusteDePermiso.Crear(Ventas.Id, PermisosDelNucleo.VerFacturas, true));
        var almacen = Funcion.Crear("Almacén", null).Valor;
        almacen.AsignarEmpresa(empresaId);
        funciones.Agregar(almacen);

        var matriz = (await new ObtenerPermisosManejador(funciones, ajustes, disponibles)
            .ManejarAsync(new ObtenerPermisos(), default)).Valor;

        Assert.Equal(
            PermisosDelNucleo.Declaraciones.Select(d => new PermisoDelCatalogoDto(d.Permiso, d.Grupo, d.Nombre, d.Descripcion)),
            matriz.Catalogo);
        Assert.Equal(
            [("Ventas", Plantilla.Ventas), ("Administración", Plantilla.Administracion), ("Dirección", Plantilla.Direccion), ("Almacén", (Plantilla?)null)],
            matriz.Funciones.Select(f => (f.Nombre, f.Plantilla)));
        Assert.All(matriz.Funciones, f => Assert.Equal(PermisosDelNucleo.Todos, f.Permisos.Select(p => p.Permiso)));
        var ventas = De(matriz, Ventas);
        Assert.Equal(
            new PermisoDeFuncionDto(PermisosDelNucleo.VerFacturas, true, false, false),
            ventas.Permisos.Single(p => p.Permiso == PermisosDelNucleo.VerFacturas));
        Assert.Equal(new SegundoFactorDeFuncionDto(false, false), ventas.SegundoFactor);
        var direccion = De(matriz, Direccion);
        Assert.Equal(
            new PermisoDeFuncionDto(PermisosDelNucleo.ConfigurarPermisos, true, true, true),
            direccion.Permisos.Single(p => p.Permiso == PermisosDelNucleo.ConfigurarPermisos));
        Assert.Equal(
            new PermisoDeFuncionDto(PermisosDelNucleo.Timbrar, true, true, false),
            direccion.Permisos.Single(p => p.Permiso == PermisosDelNucleo.Timbrar));
        Assert.Equal(new SegundoFactorDeFuncionDto(true, true), direccion.SegundoFactor);
        Assert.Equal(DeAdministracion, Concedidos(De(matriz, Administracion)));
        Assert.Empty(Concedidos(De(matriz, almacen)));
    }

    [Fact]
    public async Task Conceder_un_permiso_y_el_segundo_factor_guarda_y_registra_con_antes_y_despues()
    {
        var resultado = await Cambiar().ManejarAsync(
            new CambiarPermisos([Pedir(Ventas, true, PermisosDelNucleo.VerFacturas)]), default);

        var ventas = De(resultado.Valor, Ventas);
        Assert.Equal([PermisosDelNucleo.VerFacturas], Concedidos(ventas));
        Assert.True(ventas.SegundoFactor.Obligatorio);
        Assert.True(Ventas.SegundoFactorObligatorio);
        Assert.Equal(
            [(Ventas.Id, "VerFacturas", true)],
            ajustes.Guardados.Select(a => (a.FuncionId, a.Permiso, a.Concedido)));
        Assert.Equal(1, unidad.Guardados);
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal(
            ("permisos.cambiados", "permisos-de-funcion", (Guid?)null),
            (registro.Accion, registro.Entidad, registro.EntidadId));
        Assert.Equal(
            $$"""[{"id":"{{Ventas.Id}}","nombre":"Ventas","permisos":[],"segundoFactorObligatorio":false}]""",
            registro.Antes);
        Assert.Equal(
            $$"""[{"id":"{{Ventas.Id}}","nombre":"Ventas","permisos":["VerFacturas"],"segundoFactorObligatorio":true}]""",
            registro.Despues);
    }

    [Fact]
    public async Task Volver_a_la_plantilla_quita_los_ajustes_de_esa_funcion()
    {
        var verFacturas = AjusteDePermiso.Crear(Ventas.Id, PermisosDelNucleo.VerFacturas, true);
        var deAdministracion = AjusteDePermiso.Crear(Administracion.Id, PermisosDelNucleo.Timbrar, false);
        ajustes.Agregar(verFacturas);
        ajustes.Agregar(deAdministracion);

        var resultado = await Cambiar().ManejarAsync(new CambiarPermisos([Pedir(Ventas, false)]), default);

        Assert.Equal([deAdministracion], ajustes.Guardados);
        Assert.Empty(Concedidos(De(resultado.Valor, Ventas)));
        Assert.DoesNotContain(PermisosDelNucleo.Timbrar, Concedidos(De(resultado.Valor, Administracion)));
        var registro = Assert.Single(bitacora.Registros);
        Assert.Contains("\"VerFacturas\"", registro.Antes);
        Assert.DoesNotContain("Administración", registro.Antes);
    }

    [Fact]
    public async Task Un_ajuste_que_sigue_igual_no_se_quita_ni_se_vuelve_a_agregar()
    {
        var verFacturas = AjusteDePermiso.Crear(Ventas.Id, PermisosDelNucleo.VerFacturas, true);
        ajustes.Agregar(verFacturas);

        var resultado = await Cambiar().ManejarAsync(
            new CambiarPermisos([Pedir(Ventas, false, PermisosDelNucleo.VerFacturas, PermisosDelNucleo.Timbrar)]), default);

        Assert.Same(verFacturas, ajustes.Guardados[0]);
        Assert.Equal(["VerFacturas", "Timbrar"], ajustes.Guardados.Select(a => a.Permiso));
        Assert.Equal([PermisosDelNucleo.VerFacturas, PermisosDelNucleo.Timbrar], Concedidos(De(resultado.Valor, Ventas)));
    }

    [Fact]
    public async Task Solo_el_segundo_factor_tambien_es_un_cambio()
    {
        var resultado = await Cambiar().ManejarAsync(
            new CambiarPermisos([Pedir(Administracion, true, DeAdministracion)]), default);

        Assert.True(De(resultado.Valor, Administracion).SegundoFactor.Obligatorio);
        Assert.Empty(ajustes.Guardados);
        Assert.Single(bitacora.Registros);
        Assert.Equal(1, unidad.Guardados);
    }

    /// <summary>RF-NUC-13: desactivar un módulo no borra datos; al reactivarlo, sus permisos vuelven como estaban.</summary>
    [Fact]
    public async Task Conserva_los_ajustes_de_permisos_de_modulos_inactivos()
    {
        var deComercial = AjusteDePermiso.Crear(Ventas.Id, new Permiso("VerClientes"), true);
        ajustes.Agregar(deComercial);
        ajustes.Agregar(AjusteDePermiso.Crear(Ventas.Id, PermisosDelNucleo.VerFacturas, true));

        var resultado = await Cambiar().ManejarAsync(new CambiarPermisos([Pedir(Ventas, false)]), default);

        Assert.True(resultado.EsExito);
        Assert.Equal([deComercial], ajustes.Guardados);
        Assert.Empty(Concedidos(De(resultado.Valor, Ventas)));
        Assert.DoesNotContain(resultado.Valor.Catalogo, p => p.Permiso == new Permiso("VerClientes"));
    }

    [Fact]
    public async Task No_concede_un_permiso_de_un_modulo_inactivo()
    {
        var error = Assert.IsType<ErrorDeValidacion>((await Cambiar().ManejarAsync(
            new CambiarPermisos([Pedir(Ventas, false, new Permiso("VerClientes"))]), default)).Error);

        Assert.Equal(["Uno de los permisos no existe."], error.Errores["funciones"]);
        Assert.Equal(0, ajustes.Lecturas);
    }

    [Fact]
    public async Task Solo_registra_las_funciones_que_cambiaron()
    {
        var resultado = await Cambiar().ManejarAsync(
            new CambiarPermisos(
            [
                Pedir(Administracion, false, DeAdministracion),
                Pedir(Direccion, true, [.. PermisosDelNucleo.Todos.Where(p => p != PermisosDelNucleo.Cancelar)]),
            ]),
            default);

        Assert.True(resultado.EsExito);
        var registro = Assert.Single(bitacora.Registros);
        var despues = JsonDocument.Parse(registro.Despues!).RootElement;
        Assert.Equal(1, despues.GetArrayLength());
        Assert.Equal("Dirección", despues[0].GetProperty("nombre").GetString());
        Assert.Equal(
            ["ConfigurarEmpresa", "ConfigurarCertificados", "AdministrarModulos", "AdministrarUsuarios",
                "EditarDatosDePersonas", "ConfigurarPermisos", "VerBitacora",
                "AdministrarSeries", "VerFacturas", "Timbrar"],
            despues[0].GetProperty("permisos").EnumerateArray().Select(p => p.GetString()));
    }

    [Fact]
    public async Task Si_nada_cambia_no_guarda_ni_registra()
    {
        var resultado = await Cambiar().ManejarAsync(
            new CambiarPermisos([Pedir(Administracion, false, [.. DeAdministracion.Reverse()])]), default);

        Assert.Equal(DeAdministracion, Concedidos(De(resultado.Valor, Administracion)));
        Assert.Empty(bitacora.Registros);
        Assert.Equal(0, unidad.Guardados);
        Assert.Empty(ajustes.Guardados);
    }

    [Fact]
    public async Task Quitar_un_candado_responde_422_sin_cambiar_nada()
    {
        var resultado = await Cambiar().ManejarAsync(
            new CambiarPermisos(
            [
                Pedir(Ventas, true, PermisosDelNucleo.VerFacturas),
                Pedir(Direccion, true, PermisosDelNucleo.ConfigurarEmpresa, PermisosDelNucleo.ConfigurarCertificados, PermisosDelNucleo.ConfigurarPermisos),
            ]),
            default);

        Assert.Equal(new ErrorDeRegla(MensajesDePermisos.CandadoDePermiso), resultado.Error);
        Assert.Empty(ajustes.Guardados);
        Assert.Empty(bitacora.Registros);
        Assert.Equal(0, unidad.Guardados);
        Assert.False(Ventas.SegundoFactorObligatorio);
    }

    [Fact]
    public async Task Quitar_el_segundo_factor_a_Direccion_responde_422_sin_cambiar_las_demas()
    {
        var resultado = await Cambiar().ManejarAsync(
            new CambiarPermisos([Pedir(Ventas, true), Pedir(Direccion, false, [.. PermisosDelNucleo.Todos])]), default);

        Assert.Equal(new ErrorDeRegla("El segundo factor siempre es obligatorio para Dirección."), resultado.Error);
        Assert.False(Ventas.SegundoFactorObligatorio);
        Assert.True(Direccion.SegundoFactorObligatorio);
    }

    [Fact]
    public async Task Una_funcion_de_otra_empresa_o_que_no_existe_responde_400()
    {
        var otra = Guid.CreateVersion7();
        var deOtra = funciones.De(otra, Plantilla.Ventas);
        funciones.EmpresaActiva = empresaId;

        var ajena = Assert.IsType<ErrorDeValidacion>((await Cambiar().ManejarAsync(
            new CambiarPermisos([Pedir(deOtra, false, PermisosDelNucleo.Timbrar)]), default)).Error);
        var inexistente = Assert.IsType<ErrorDeValidacion>((await Cambiar().ManejarAsync(
            new CambiarPermisos([new PermisosDeFuncion(Guid.CreateVersion7(), [], false)]), default)).Error);

        Assert.Equal(["Una de las funciones no existe en esta empresa."], ajena.Errores["funciones"]);
        Assert.Equal(["Una de las funciones no existe en esta empresa."], inexistente.Errores["funciones"]);
        Assert.Empty(ajustes.Guardados);
    }

    public static TheoryData<int, string> Invalidos => new()
    {
        { 0, "Indica al menos una función para cambiar sus permisos." },
        { 1, "Indica al menos una función para cambiar sus permisos." },
        { 2, "Indica los permisos de cada función, aunque la lista esté vacía." },
        { 3, "Indica los permisos de cada función, aunque la lista esté vacía." },
        { 4, "Uno de los permisos no existe." },
        { 5, "Cada función puede aparecer una sola vez." },
    };

    private CambiarPermisos Invalido(int caso) => caso switch
    {
        0 => new CambiarPermisos(null),
        1 => new CambiarPermisos([]),
        2 => new CambiarPermisos([new PermisosDeFuncion(Ventas.Id, null, false)]),
        3 => new CambiarPermisos([null!]),
        4 => new CambiarPermisos([new PermisosDeFuncion(Ventas.Id, [new Permiso("NoExiste")], false)]),
        _ => new CambiarPermisos([Pedir(Ventas, false), Pedir(Ventas, true)]),
    };

    [Theory]
    [MemberData(nameof(Invalidos))]
    public async Task Datos_invalidos_responden_400_por_campo(int caso, string mensaje)
    {
        var error = Assert.IsType<ErrorDeValidacion>((await Cambiar().ManejarAsync(Invalido(caso), default)).Error);

        Assert.Equal([mensaje], error.Errores["funciones"]);
        Assert.Equal(0, ajustes.Lecturas);
    }

    [Fact]
    public async Task Si_otra_persona_los_cambio_al_mismo_tiempo_responde_409()
    {
        unidad = new UnidadDeTrabajoFalsa(new ErrorDeConflicto("El registro ya existe."));

        var resultado = await Cambiar().ManejarAsync(
            new CambiarPermisos([Pedir(Ventas, false, PermisosDelNucleo.Timbrar)]), default);

        Assert.Equal(
            new ErrorDeConflicto(
                "Otra persona cambió los permisos al mismo tiempo. Vuelve a cargar la página e inténtalo de nuevo."),
            resultado.Error);
    }

    [Fact]
    public async Task Otro_error_al_guardar_se_regresa_tal_cual()
    {
        var falla = new ErrorDeRegla("otra falla");
        unidad = new UnidadDeTrabajoFalsa(falla);

        var resultado = await Cambiar().ManejarAsync(
            new CambiarPermisos([Pedir(Ventas, false, PermisosDelNucleo.Timbrar)]), default);

        Assert.Same(falla, resultado.Error);
    }
}
