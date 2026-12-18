using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Sucursales;
using Zurqen.Nucleo.Contratos.Sucursales;
using Zurqen.Nucleo.Dominio.Sucursales;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>RF-NUC-14 y RF-NUC-05: alta, edición, estado y consulta de sucursales.</summary>
public sealed class SucursalesManejadoresTests
{
    private readonly SucursalesEnMemoria sucursales = new();
    private readonly CatalogosFalsos catalogos = new();
    private readonly BitacoraEnMemoria bitacora = new();
    private readonly UnidadDeTrabajoFalsa unidad = new();

    // A las 5:00 UTC del 1 de enero todavía es 31 de diciembre en el centro de México.
    private readonly RelojFalso reloj = new(new DateTimeOffset(2027, 1, 1, 5, 0, 0, TimeSpan.Zero));

    private static UnidadDeTrabajoFalsa QueFalla(Error error) => new(Resultado.Fallo(error));

    private Task<Resultado<SucursalDto>> Alta(
        string? clave, string? nombre, string? cp, IUnidadDeTrabajo? otra = null) =>
        new CrearSucursalManejador(sucursales, catalogos, bitacora, otra ?? unidad, reloj)
            .ManejarAsync(new CrearSucursal(clave, nombre, cp), default);

    private Task<Resultado<SucursalDto>> Editar(
        Guid id, string? clave, string? nombre, string? cp, IUnidadDeTrabajo? otra = null) =>
        new EditarSucursalManejador(sucursales, catalogos, bitacora, otra ?? unidad, reloj)
            .ManejarAsync(new EditarSucursal(id, new CambiosDeSucursal(clave, nombre, cp)), default);

    private Task<Resultado<SucursalDto>> Estado(Guid id, bool activa, IUnidadDeTrabajo? otra = null) =>
        new CambiarEstadoDeSucursalManejador(sucursales, bitacora, otra ?? unidad)
            .ManejarAsync(new CambiarEstadoDeSucursal(id, activa), default);

    private Sucursal Guardada(string clave = "NORTE", string nombre = "Sucursal Norte")
    {
        var sucursal = Crear.Sucursal(clave, nombre);
        sucursales.Agregar(sucursal);
        return sucursal;
    }

    private static SucursalDto Dto(Sucursal s) => new(s.Id, s.Clave, s.Nombre, s.CodigoPostal, s.Activa);

    private void NadaSeGuardo()
    {
        Assert.Equal(0, unidad.Guardados);
        Assert.Empty(bitacora.Registros);
    }

    private void SeRegistro(string accion, Guid id, string? antes, string despues)
    {
        Assert.Equal(1, unidad.Guardados);
        var r = Assert.Single(bitacora.Registros);
        Assert.Equal(
            (accion, "sucursal", (Guid?)id, antes, despues), (r.Accion, r.Entidad, r.EntidadId, r.Antes, r.Despues));
    }

    [Fact]
    public async Task El_alta_guarda_registra_y_regresa_la_sucursal()
    {
        var dto = (await Alta(" norte ", " Norte ", "64000")).Valor;

        var guardada = Assert.Single(sucursales.Guardadas);
        Assert.Equal(new SucursalDto(guardada.Id, "NORTE", "Norte", "64000", true), dto);
        Assert.Equal([new DateOnly(2026, 12, 31)], catalogos.Fechas);
        SeRegistro("sucursal.creada", guardada.Id, null,
            """{"clave":"NORTE","nombre":"Norte","codigoPostal":"64000","activa":true}""");
    }

    [Fact]
    public async Task El_alta_con_datos_mal_formados_no_consulta_el_catalogo()
    {
        var error = Assert.IsType<ErrorDeValidacion>((await Alta(null, "Norte", "640")).Error);

        Assert.Equal(["clave", "codigoPostal"], error.Errores.Keys);
        Assert.Empty(catalogos.Fechas);
        NadaSeGuardo();
    }

    [Fact]
    public async Task El_alta_con_un_codigo_postal_sin_vigencia_se_rechaza()
    {
        var error = Assert.IsType<ErrorDeValidacion>((await Alta("NORTE", "Norte", "99999")).Error);

        Assert.Equal(["codigoPostal"], error.Errores.Keys);
        Assert.Empty(sucursales.Guardadas);
        NadaSeGuardo();
    }

    [Fact]
    public async Task El_alta_con_una_clave_repetida_es_conflicto_aunque_este_desactivada()
    {
        Guardada().Desactivar(hayOtraActiva: true);

        var error = (await Alta("norte", "Otra", "64000")).Error;

        Assert.Equal(new ErrorDeConflicto("Ya hay otra sucursal con la clave NORTE."), error);
        Assert.Single(sucursales.Guardadas);
        NadaSeGuardo();
    }

    [Fact]
    public async Task El_alta_explica_el_duplicado_que_rechaza_la_base_y_propaga_lo_demas()
    {
        var duplicada = await Alta("A", "A", "64000", QueFalla(new ErrorDeConflicto("El registro ya existe.")));
        var otra = await Alta("B", "B", "64000", QueFalla(new ErrorDeRegla("Otra cosa.")));

        Assert.Equal(new ErrorDeConflicto("Ya hay otra sucursal con la clave A."), duplicada.Error);
        Assert.Equal(new ErrorDeRegla("Otra cosa."), otra.Error);
    }

    [Fact]
    public async Task Editar_guarda_y_registra_antes_y_despues()
    {
        var sucursal = Guardada();

        var dto = (await Editar(sucursal.Id, "centro", "Centro", "06600")).Valor;

        Assert.Equal(new SucursalDto(sucursal.Id, "CENTRO", "Centro", "06600", true), dto);
        Assert.Equal([new DateOnly(2026, 12, 31)], catalogos.Fechas);
        SeRegistro("sucursal.editada", sucursal.Id,
            """{"clave":"NORTE","nombre":"Sucursal Norte","codigoPostal":"64000","activa":true}""",
            """{"clave":"CENTRO","nombre":"Centro","codigoPostal":"06600","activa":true}""");
    }

    [Fact]
    public async Task Editar_conservando_la_clave_no_choca_consigo_misma()
    {
        var sucursal = Guardada();

        Assert.Equal("Otro nombre", (await Editar(sucursal.Id, "NORTE", "Otro nombre", "64000")).Valor.Nombre);
    }

    [Fact]
    public async Task Editar_sin_cambios_no_guarda_ni_registra()
    {
        var sucursal = Guardada();

        Assert.Equal(Dto(sucursal), (await Editar(sucursal.Id, "NORTE", "Sucursal Norte", "64000")).Valor);
        NadaSeGuardo();
    }

    [Fact]
    public async Task Editar_rechaza_datos_invalidos_claves_usadas_y_sucursales_que_no_existen()
    {
        var sucursal = Guardada();
        Guardada("SUR", "Sur");

        var malFormado = Assert.IsType<ErrorDeValidacion>((await Editar(sucursal.Id, "NORTE", " ", "64000")).Error);
        var sinVigencia = Assert.IsType<ErrorDeValidacion>((await Editar(sucursal.Id, "NORTE", "N", "99999")).Error);
        var repetida = (await Editar(sucursal.Id, "SUR", "Norte", "64000")).Error;
        var inexistente = (await Editar(Guid.CreateVersion7(), "X", "X", "64000")).Error;

        Assert.Equal(["nombre"], malFormado.Errores.Keys);
        Assert.Equal(["codigoPostal"], sinVigencia.Errores.Keys);
        Assert.Equal(new ErrorDeConflicto("Ya hay otra sucursal con la clave SUR."), repetida);
        Assert.Equal(new ErrorNoEncontrado("La sucursal no existe."), inexistente);
        NadaSeGuardo();
    }

    [Fact]
    public async Task Editar_explica_el_duplicado_que_rechaza_la_base_y_propaga_lo_demas()
    {
        var sucursal = Guardada();

        var duplicada = await Editar(
            sucursal.Id, "A", "A", "64000", QueFalla(new ErrorDeConflicto("El registro ya existe.")));
        var otra = await Editar(sucursal.Id, "B", "B", "64000", QueFalla(new ErrorDeRegla("Otra cosa.")));

        Assert.Equal(new ErrorDeConflicto("Ya hay otra sucursal con la clave A."), duplicada.Error);
        Assert.Equal(new ErrorDeRegla("Otra cosa."), otra.Error);
    }

    [Fact]
    public async Task Desactivar_con_otra_activa_bloquea_antes_de_leer_guarda_y_registra()
    {
        var sucursal = Guardada();
        Guardada("SUR", "Sur");

        Assert.False((await Estado(sucursal.Id, activa: false)).Valor.Activa);

        Assert.False(sucursal.Activa);
        Assert.True(sucursales.LeidaConBloqueo);
        SeRegistro("sucursal.desactivada", sucursal.Id,
            """{"clave":"NORTE","nombre":"Sucursal Norte","codigoPostal":"64000","activa":true}""",
            """{"clave":"NORTE","nombre":"Sucursal Norte","codigoPostal":"64000","activa":false}""");
    }

    [Fact]
    public async Task No_se_desactiva_la_unica_activa_aunque_haya_otras_desactivadas()
    {
        var sucursal = Guardada();
        Guardada("SUR", "Sur").Desactivar(hayOtraActiva: true);

        Assert.IsType<ErrorDeRegla>((await Estado(sucursal.Id, activa: false)).Error);

        Assert.True(sucursal.Activa);
        NadaSeGuardo();
    }

    [Fact]
    public async Task Activar_guarda_y_registra()
    {
        var sucursal = Guardada();
        sucursal.Desactivar(hayOtraActiva: true);

        Assert.True((await Estado(sucursal.Id, activa: true)).Valor.Activa);

        SeRegistro("sucursal.activada", sucursal.Id,
            """{"clave":"NORTE","nombre":"Sucursal Norte","codigoPostal":"64000","activa":false}""",
            """{"clave":"NORTE","nombre":"Sucursal Norte","codigoPostal":"64000","activa":true}""");
    }

    [Fact]
    public async Task Pedir_el_estado_que_ya_tiene_no_cambia_nada()
    {
        var sucursal = Guardada();

        Assert.Equal(Dto(sucursal), (await Estado(sucursal.Id, activa: true)).Valor);
        NadaSeGuardo();
    }

    [Fact]
    public async Task Cambiar_el_estado_informa_si_no_existe_o_si_no_se_pudo_guardar()
    {
        var sucursal = Guardada();
        Guardada("SUR", "Sur");

        Assert.Equal(
            new ErrorNoEncontrado("La sucursal no existe."), (await Estado(Guid.CreateVersion7(), activa: true)).Error);
        Assert.Equal(
            new ErrorDeRegla("Otra cosa."),
            (await Estado(sucursal.Id, activa: false, QueFalla(new ErrorDeRegla("Otra cosa.")))).Error);
    }

    [Fact]
    public async Task Listar_pagina_todas_y_revisa_el_limite()
    {
        Guardada();
        Guardada("SUR", "Sur").Desactivar(hayOtraActiva: true);
        var manejador = new ListarSucursalesManejador(sucursales);

        var primera = (await manejador.ManejarAsync(new ListarSucursales(null, 1), default)).Valor;
        var segunda = (await manejador.ManejarAsync(new ListarSucursales(primera.SiguienteCursor, 1), default)).Valor;
        var invalida = (await manejador.ManejarAsync(new ListarSucursales(null, 0), default)).Error;

        Assert.Equal(
            sucursales.Guardadas.OrderBy(s => s.Id).Select(Dto), primera.Elementos.Concat(segunda.Elementos));
        Assert.Null(segunda.SiguienteCursor);
        Assert.Equal(["limite"], Assert.IsType<ErrorDeValidacion>(invalida).Errores.Keys);
    }

    [Fact]
    public async Task Los_demas_modulos_ven_la_sucursal_aunque_este_desactivada()
    {
        var sucursal = Guardada();
        sucursal.Desactivar(hayOtraActiva: true);
        var consulta = new ConsultaSucursales(sucursales);

        Assert.Equal(
            new SucursalDeEmpresa(sucursal.Id, "NORTE", "Sucursal Norte", "64000", false),
            await consulta.ObtenerAsync(sucursal.Id, default));
        Assert.Null(await consulta.ObtenerAsync(Guid.CreateVersion7(), default));
    }
}
