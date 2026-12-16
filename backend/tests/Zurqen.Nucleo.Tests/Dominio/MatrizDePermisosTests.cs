using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>RF-NUC-03 (S1 D5): permisos por plantilla, ajustes de la empresa y candados de Dirección.</summary>
public sealed class MatrizDePermisosTests
{
    private static readonly Permiso[] DeAdministracion =
        [Permiso.VerBitacora, Permiso.AdministrarSeries, Permiso.VerFacturas, Permiso.Timbrar, Permiso.Cancelar];

    private static readonly Permiso[] Candados =
        [Permiso.ConfigurarEmpresa, Permiso.ConfigurarCertificados, Permiso.AdministrarUsuarios, Permiso.ConfigurarPermisos];

    private readonly IReadOnlyList<Funcion> deSistema = Funcion.DeSistema();

    private Funcion Ventas => deSistema[0];

    private Funcion Administracion => deSistema[1];

    private Funcion Direccion => deSistema[2];

    private MatrizDePermisos Matriz(params AjusteDePermiso[] ajustes) => MatrizDePermisos.De(deSistema, ajustes);

    [Fact]
    public void Sin_ajustes_cada_funcion_tiene_los_permisos_de_su_plantilla()
    {
        var matriz = Matriz();

        Assert.Equal(Enum.GetValues<Permiso>().ToHashSet(), matriz.PermisosDe(Direccion));
        Assert.Equal(DeAdministracion.ToHashSet(), matriz.PermisosDe(Administracion));
        Assert.Empty(matriz.PermisosDe(Ventas));
    }

    [Fact]
    public void Una_funcion_sin_plantilla_empieza_sin_permisos()
    {
        var almacen = Funcion.Crear("Almacén", null).Valor;

        Assert.Empty(MatrizDePermisos.De([almacen], []).PermisosDe(almacen));
        Assert.All(Enum.GetValues<Permiso>(), p => Assert.False(MatrizDePermisos.Predeterminado(null, p)));
    }

    [Fact]
    public void Una_funcion_basada_en_una_plantilla_toma_sus_permisos()
    {
        var cobranza = Funcion.Crear("Cobranza", Plantilla.Administracion).Valor;

        Assert.Equal(DeAdministracion.ToHashSet(), MatrizDePermisos.De([cobranza], []).PermisosDe(cobranza));
        Assert.False(MatrizDePermisos.TieneCandado(cobranza, Permiso.ConfigurarEmpresa));
    }

    [Fact]
    public void Los_ajustes_conceden_y_quitan_sobre_la_plantilla()
    {
        var matriz = Matriz(
            AjusteDePermiso.Crear(Ventas.Id, Permiso.VerFacturas, true),
            AjusteDePermiso.Crear(Administracion.Id, Permiso.Timbrar, false));

        Assert.Equal(new HashSet<Permiso> { Permiso.VerFacturas }, matriz.PermisosDe(Ventas));
        Assert.Equal(DeAdministracion.Except([Permiso.Timbrar]).ToHashSet(), matriz.PermisosDe(Administracion));
        Assert.True(matriz.Concede(Ventas, Permiso.VerFacturas));
        Assert.False(matriz.Concede(Administracion, Permiso.Timbrar));
    }

    [Fact]
    public void Un_ajuste_igual_a_la_plantilla_no_cambia_nada()
    {
        var matriz = Matriz(AjusteDePermiso.Crear(Administracion.Id, Permiso.Timbrar, true));

        Assert.Equal(DeAdministracion.ToHashSet(), matriz.PermisosDe(Administracion));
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
        var matriz = Matriz(AjusteDePermiso.Crear(Direccion.Id, Permiso.Timbrar, false));

        Assert.False(matriz.Concede(Direccion, Permiso.Timbrar));
        Assert.False(MatrizDePermisos.TieneCandado(Direccion, Permiso.Timbrar));
        Assert.False(MatrizDePermisos.TieneCandado(Administracion, Permiso.ConfigurarEmpresa));
    }

    [Fact]
    public void Se_ignoran_los_ajustes_de_permisos_retirados_o_de_funciones_que_no_son_de_la_empresa()
    {
        var retirado = AjusteDePermiso.Crear(Ventas.Id, Permiso.Timbrar, true);
        typeof(AjusteDePermiso).GetProperty(nameof(AjusteDePermiso.Permiso))!.SetValue(retirado, "PermisoRetirado");
        var numerico = AjusteDePermiso.Crear(Ventas.Id, Permiso.Timbrar, true);
        typeof(AjusteDePermiso).GetProperty(nameof(AjusteDePermiso.Permiso))!.SetValue(numerico, "7");
        var ajena = AjusteDePermiso.Crear(Guid.CreateVersion7(), Permiso.Timbrar, true);

        var matriz = Matriz(retirado, numerico, ajena);

        Assert.Empty(matriz.PermisosDe(Ventas));
    }

    [Fact]
    public void Una_persona_con_varias_funciones_tiene_la_suma_y_un_id_desconocido_no_da_nada()
    {
        var matriz = Matriz(AjusteDePermiso.Crear(Ventas.Id, Permiso.ConfigurarEmpresa, true));

        Assert.Equal(
            DeAdministracion.Append(Permiso.ConfigurarEmpresa).ToHashSet(),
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
        var matriz = MatrizDePermisos.De([Direccion, Ventas, Administracion], []);

        Assert.Equal([Ventas, Administracion, Direccion], matriz.Funciones);
        Assert.Same(Administracion, matriz.Buscar(Administracion.Id));
        Assert.Null(matriz.Buscar(Guid.CreateVersion7()));
    }

    [Fact]
    public void El_detalle_dice_el_valor_el_de_la_plantilla_y_el_candado_de_cada_permiso()
    {
        var matriz = Matriz(AjusteDePermiso.Crear(Direccion.Id, Permiso.Timbrar, false));

        var detalle = matriz.Detalle(Direccion);

        Assert.Equal(Enum.GetValues<Permiso>(), detalle.Select(d => d.Permiso));
        Assert.Equal(new PermisoDeFuncion(Permiso.Timbrar, false, true, false), detalle.Single(d => d.Permiso == Permiso.Timbrar));
        Assert.Equal(
            new PermisoDeFuncion(Permiso.ConfigurarEmpresa, true, true, true),
            detalle.Single(d => d.Permiso == Permiso.ConfigurarEmpresa));
        Assert.Equal(
            new PermisoDeFuncion(Permiso.VerFacturas, false, false, false),
            matriz.Detalle(Ventas).Single(d => d.Permiso == Permiso.VerFacturas));
    }

    [Fact]
    public void Los_ajustes_para_una_configuracion_son_solo_las_diferencias_con_la_plantilla()
    {
        var deseados = DeAdministracion.Except([Permiso.Cancelar]).Append(Permiso.ConfigurarEmpresa).ToHashSet();

        var ajustes = MatrizDePermisos.AjustesPara(Administracion, deseados).Valor;

        Assert.Equal(
            [(Permiso.ConfigurarEmpresa.ToString(), true), (Permiso.Cancelar.ToString(), false)],
            ajustes.Select(a => (a.Permiso, a.Concedido)));
        Assert.All(ajustes, a => Assert.Equal(Administracion.Id, a.FuncionId));
        Assert.Equal(deseados, Matriz([.. ajustes]).PermisosDe(Administracion));
    }

    [Fact]
    public void Volver_a_la_plantilla_no_deja_ajustes()
    {
        Assert.Empty(MatrizDePermisos.AjustesPara(Ventas, new HashSet<Permiso>()).Valor);
        Assert.Empty(MatrizDePermisos.AjustesPara(Direccion, Enum.GetValues<Permiso>().ToHashSet()).Valor);
    }

    [Theory]
    [InlineData(Permiso.ConfigurarEmpresa)]
    [InlineData(Permiso.ConfigurarCertificados)]
    [InlineData(Permiso.AdministrarUsuarios)]
    [InlineData(Permiso.ConfigurarPermisos)]
    public void Quitar_un_candado_de_Direccion_es_un_error_de_regla(Permiso candado)
    {
        var deseados = Enum.GetValues<Permiso>().Except([candado]).ToHashSet();

        var error = Assert.IsType<ErrorDeRegla>(MatrizDePermisos.AjustesPara(Direccion, deseados).Error);

        Assert.Equal(
            "Dirección siempre conserva los permisos de configurar la empresa, sus certificados, los usuarios y los "
            + "permisos, para que nadie quede fuera de ZURQEN.",
            error.Mensaje);
    }

    [Fact]
    public void Direccion_puede_quedarse_solo_con_sus_candados()
    {
        var ajustes = MatrizDePermisos.AjustesPara(Direccion, Candados.ToHashSet()).Valor;

        Assert.Equal(5, ajustes.Count);
        Assert.All(ajustes, a => Assert.False(a.Concedido));
    }
}
