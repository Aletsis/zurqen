using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>
/// RF-NUC-03 (S1 D5): permisos por plantilla, ajustes de la empresa y candados de Dirección. RF-NUC-13 (S2 D9): solo
/// cuentan los permisos disponibles en la empresa.
/// </summary>
public sealed class MatrizDePermisosTests
{
    private static readonly Permiso[] DeAdministracion =
    [
        PermisosDelNucleo.VerBitacora, PermisosDelNucleo.AdministrarSeries, PermisosDelNucleo.VerFacturas,
        PermisosDelNucleo.Timbrar, PermisosDelNucleo.Cancelar,
    ];

    private static readonly Permiso[] Candados =
    [
        PermisosDelNucleo.ConfigurarEmpresa, PermisosDelNucleo.ConfigurarCertificados, PermisosDelNucleo.AdministrarModulos,
        PermisosDelNucleo.AdministrarUsuarios, PermisosDelNucleo.ConfigurarPermisos,
    ];

    /// <summary>Un permiso de otro módulo que Ventas tiene por omisión.</summary>
    private static readonly DeclaracionDePermiso VerClientes = new(
        new Permiso("VerClientes"), "Comercial", "Ver clientes", "Consultar clientes.",
        PlantillasConPermiso.Ventas | PlantillasConPermiso.Administracion);

    private static readonly IReadOnlyList<DeclaracionDePermiso> Declaradas = PermisosDelNucleo.Declaraciones;

    private readonly IReadOnlyList<Funcion> deSistema = Funcion.DeSistema();

    private Funcion Ventas => deSistema[0];

    private Funcion Administracion => deSistema[1];

    private Funcion Direccion => deSistema[2];

    private MatrizDePermisos Matriz(params AjusteDePermiso[] ajustes) => MatrizDePermisos.De(Declaradas, deSistema, ajustes);

    [Fact]
    public void Sin_ajustes_cada_funcion_tiene_los_permisos_de_su_plantilla_en_el_orden_del_catalogo()
    {
        var matriz = Matriz();

        Assert.Equal(Declaradas.Select(d => d.Permiso), matriz.PermisosDe(Direccion));
        Assert.Equal(DeAdministracion, matriz.PermisosDe(Administracion));
        Assert.Empty(matriz.PermisosDe(Ventas));
        Assert.Equal(Declaradas.Select(d => d.Permiso), matriz.Permisos);
    }

    [Fact]
    public void Las_plantillas_toman_lo_que_declaro_el_modulo_de_cada_permiso()
    {
        var matriz = MatrizDePermisos.De([.. Declaradas, VerClientes], deSistema, []);

        Assert.Equal([VerClientes.Permiso], matriz.PermisosDe(Ventas));
        Assert.Equal([.. DeAdministracion, VerClientes.Permiso], matriz.PermisosDe(Administracion));
        Assert.True(matriz.Predeterminado(Plantilla.Ventas, VerClientes.Permiso));
        Assert.False(matriz.Predeterminado(Plantilla.Ventas, PermisosDelNucleo.VerBitacora));
    }

    [Fact]
    public void Un_permiso_que_no_esta_disponible_no_se_concede_ni_aunque_haya_un_ajuste()
    {
        var matriz = MatrizDePermisos.De(
            Declaradas, deSistema, [AjusteDePermiso.Crear(Ventas.Id, VerClientes.Permiso, true)]);

        Assert.False(matriz.Existe(VerClientes.Permiso));
        Assert.False(matriz.Concede(Ventas, VerClientes.Permiso));
        Assert.False(matriz.Concede(Direccion, VerClientes.Permiso));
        Assert.False(matriz.Predeterminado(Plantilla.Direccion, VerClientes.Permiso));
        Assert.DoesNotContain(VerClientes.Permiso, matriz.PermisosDe(Direccion));
        Assert.True(matriz.Existe(PermisosDelNucleo.VerBitacora));
    }

    [Fact]
    public void Un_candado_que_no_esta_disponible_no_se_concede()
    {
        var soloBitacora = Declaradas.Where(d => d.Permiso == PermisosDelNucleo.VerBitacora).ToList();

        var matriz = MatrizDePermisos.De(soloBitacora, deSistema, []);

        Assert.False(matriz.Concede(Direccion, PermisosDelNucleo.ConfigurarEmpresa));
        Assert.Equal([PermisosDelNucleo.VerBitacora], matriz.PermisosDe(Direccion));
    }

    [Fact]
    public void Una_funcion_sin_plantilla_empieza_sin_permisos()
    {
        var almacen = Funcion.Crear("Almacén", null).Valor;

        var matriz = MatrizDePermisos.De(Declaradas, [almacen], []);

        Assert.Empty(matriz.PermisosDe(almacen));
        Assert.All(Declaradas, d => Assert.False(matriz.Predeterminado(null, d.Permiso)));
    }

    [Fact]
    public void Una_funcion_basada_en_una_plantilla_toma_sus_permisos()
    {
        var cobranza = Funcion.Crear("Cobranza", Plantilla.Administracion).Valor;

        Assert.Equal(DeAdministracion, MatrizDePermisos.De(Declaradas, [cobranza], []).PermisosDe(cobranza));
        Assert.False(MatrizDePermisos.TieneCandado(cobranza, PermisosDelNucleo.ConfigurarEmpresa));
    }

    [Fact]
    public void Los_ajustes_conceden_y_quitan_sobre_la_plantilla()
    {
        var matriz = Matriz(
            AjusteDePermiso.Crear(Ventas.Id, PermisosDelNucleo.VerFacturas, true),
            AjusteDePermiso.Crear(Administracion.Id, PermisosDelNucleo.Timbrar, false));

        Assert.Equal([PermisosDelNucleo.VerFacturas], matriz.PermisosDe(Ventas));
        Assert.Equal(DeAdministracion.Except([PermisosDelNucleo.Timbrar]), matriz.PermisosDe(Administracion));
        Assert.True(matriz.Concede(Ventas, PermisosDelNucleo.VerFacturas));
        Assert.False(matriz.Concede(Administracion, PermisosDelNucleo.Timbrar));
    }

    [Fact]
    public void Un_ajuste_igual_a_la_plantilla_no_cambia_nada()
    {
        var matriz = Matriz(AjusteDePermiso.Crear(Administracion.Id, PermisosDelNucleo.Timbrar, true));

        Assert.Equal(DeAdministracion, matriz.PermisosDe(Administracion));
    }

    [Fact]
    public void Los_candados_de_Direccion_no_se_pierden_aunque_haya_un_ajuste_guardado()
    {
        var matriz = Matriz([.. Candados.Select(p => AjusteDePermiso.Crear(Direccion.Id, p, false))]);

        Assert.All(Candados, p => Assert.True(matriz.Concede(Direccion, p)));
        Assert.All(Candados, p => Assert.True(MatrizDePermisos.TieneCandado(Direccion, p)));
        Assert.Equal(Candados.ToHashSet(), MatrizDePermisos.CandadosDeDireccion);
    }

    [Fact]
    public void Direccion_si_puede_perder_los_permisos_sin_candado()
    {
        var matriz = Matriz(AjusteDePermiso.Crear(Direccion.Id, PermisosDelNucleo.Timbrar, false));

        Assert.False(matriz.Concede(Direccion, PermisosDelNucleo.Timbrar));
        Assert.False(MatrizDePermisos.TieneCandado(Direccion, PermisosDelNucleo.Timbrar));
        Assert.False(MatrizDePermisos.TieneCandado(Administracion, PermisosDelNucleo.ConfigurarEmpresa));
    }

    [Fact]
    public void Se_ignoran_los_ajustes_de_permisos_retirados_o_de_funciones_que_no_son_de_la_empresa()
    {
        var retirado = AjusteDePermiso.Crear(Ventas.Id, new Permiso("PermisoRetirado"), true);
        var numerico = AjusteDePermiso.Crear(Ventas.Id, new Permiso("7"), true);
        var ajena = AjusteDePermiso.Crear(Guid.CreateVersion7(), PermisosDelNucleo.Timbrar, true);

        var matriz = Matriz(retirado, numerico, ajena);

        Assert.Empty(matriz.PermisosDe(Ventas));
    }

    [Fact]
    public void Una_persona_con_varias_funciones_tiene_la_suma_y_un_id_desconocido_no_da_nada()
    {
        var matriz = Matriz(AjusteDePermiso.Crear(Ventas.Id, PermisosDelNucleo.ConfigurarEmpresa, true));

        Assert.Equal(
            [PermisosDelNucleo.ConfigurarEmpresa, .. DeAdministracion],
            matriz.PermisosDe([Ventas.Id, Administracion.Id]));
        Assert.Empty(matriz.PermisosDe([Guid.CreateVersion7()]));
        Assert.Empty(matriz.PermisosDe([]));
    }

    [Fact]
    public void Exige_segundo_factor_si_alguna_de_las_funciones_lo_exige()
    {
        var matriz = Matriz();

        Assert.True(matriz.ExigeSegundoFactor([Ventas.Id, Direccion.Id]));
        Assert.False(matriz.ExigeSegundoFactor([Ventas.Id, Administracion.Id]));
        Assert.False(matriz.ExigeSegundoFactor([Guid.CreateVersion7()]));
    }

    [Fact]
    public void Lista_las_funciones_en_orden_y_las_busca_por_id()
    {
        var matriz = MatrizDePermisos.De(Declaradas, [Direccion, Ventas, Administracion], []);

        Assert.Equal([Ventas, Administracion, Direccion], matriz.Funciones);
        Assert.Same(Administracion, matriz.Buscar(Administracion.Id));
        Assert.Null(matriz.Buscar(Guid.CreateVersion7()));
    }

    [Fact]
    public void El_detalle_dice_el_valor_el_de_la_plantilla_y_el_candado_de_cada_permiso()
    {
        var matriz = Matriz(AjusteDePermiso.Crear(Direccion.Id, PermisosDelNucleo.Timbrar, false));

        var detalle = matriz.Detalle(Direccion);

        Assert.Equal(Declaradas.Select(d => d.Permiso), detalle.Select(d => d.Permiso));
        Assert.Equal(
            new PermisoDeFuncion(PermisosDelNucleo.Timbrar, false, true, false),
            detalle.Single(d => d.Permiso == PermisosDelNucleo.Timbrar));
        Assert.Equal(
            new PermisoDeFuncion(PermisosDelNucleo.ConfigurarEmpresa, true, true, true),
            detalle.Single(d => d.Permiso == PermisosDelNucleo.ConfigurarEmpresa));
        Assert.Equal(
            new PermisoDeFuncion(PermisosDelNucleo.VerFacturas, false, false, false),
            matriz.Detalle(Ventas).Single(d => d.Permiso == PermisosDelNucleo.VerFacturas));
    }

    [Fact]
    public void Los_ajustes_para_una_configuracion_son_solo_las_diferencias_con_la_plantilla()
    {
        var deseados = DeAdministracion
            .Except([PermisosDelNucleo.Cancelar])
            .Append(PermisosDelNucleo.ConfigurarEmpresa)
            .ToHashSet();

        var ajustes = Matriz().AjustesPara(Administracion, deseados).Valor;

        Assert.Equal(
            [("ConfigurarEmpresa", true), ("Cancelar", false)],
            ajustes.Select(a => (a.Permiso, a.Concedido)));
        Assert.All(ajustes, a => Assert.Equal(Administracion.Id, a.FuncionId));
        Assert.Equal(deseados, Matriz([.. ajustes]).PermisosDe(Administracion).ToHashSet());
    }

    [Fact]
    public void Los_ajustes_solo_cubren_los_permisos_disponibles()
    {
        var ajustes = Matriz().AjustesPara(Ventas, new HashSet<Permiso> { VerClientes.Permiso }).Valor;

        Assert.Empty(ajustes);
    }

    [Fact]
    public void Volver_a_la_plantilla_no_deja_ajustes()
    {
        Assert.Empty(Matriz().AjustesPara(Ventas, new HashSet<Permiso>()).Valor);
        Assert.Empty(Matriz().AjustesPara(Direccion, Declaradas.Select(d => d.Permiso).ToHashSet()).Valor);
    }

    [Theory]
    [InlineData(PermisoDelNucleo.ConfigurarEmpresa)]
    [InlineData(PermisoDelNucleo.ConfigurarCertificados)]
    [InlineData(PermisoDelNucleo.AdministrarModulos)]
    [InlineData(PermisoDelNucleo.AdministrarUsuarios)]
    [InlineData(PermisoDelNucleo.ConfigurarPermisos)]
    public void Quitar_un_candado_de_Direccion_es_un_error_de_regla(PermisoDelNucleo candado)
    {
        var deseados = Declaradas.Select(d => d.Permiso).Except([Permiso.De(candado)]).ToHashSet();

        var error = Assert.IsType<ErrorDeRegla>(Matriz().AjustesPara(Direccion, deseados).Error);

        Assert.Equal(
            "Dirección siempre conserva los permisos de configurar la empresa, sus certificados, los usuarios, los "
            + "permisos y los módulos, para que nadie quede fuera de ZURQEN.",
            error.Mensaje);
    }

    [Fact]
    public void Direccion_puede_quedarse_solo_con_sus_candados()
    {
        var ajustes = Matriz().AjustesPara(Direccion, Candados.ToHashSet()).Valor;

        Assert.Equal(Declaradas.Count - Candados.Length, ajustes.Count);
        Assert.All(ajustes, a => Assert.False(a.Concedido));
    }
}
