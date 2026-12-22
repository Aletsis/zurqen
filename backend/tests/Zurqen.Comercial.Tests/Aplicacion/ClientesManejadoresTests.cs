using Zurqen.Comercial.Aplicacion.Clientes;
using Zurqen.Comercial.Contratos.Clientes;
using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Comercial.Tests.Soporte;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Tests.Aplicacion;

/// <summary>RF-COM-01, RF-COM-02 y RF-NUC-05: alta, edición, baja y consulta de clientes.</summary>
public sealed class ClientesManejadoresTests
{
    private readonly ClientesEnMemoria clientes = new();
    private readonly CatalogosFalsos catalogos = new();
    private readonly BitacoraEnMemoria bitacora = new();
    private readonly UnidadDeTrabajoFalsa unidad = new();

    // A las 5:00 UTC del 1 de enero todavía es 31 de diciembre en el centro de México.
    private readonly RelojFijo reloj = new(new DateTimeOffset(2027, 1, 1, 5, 0, 0, TimeSpan.Zero));

    private static UnidadDeTrabajoFalsa QueFalla(Error error) => new(Resultado.Fallo(error));

    private Task<Resultado<ClienteDto>> Alta(
        string rfc = "ABC010101AB1", string regimen = "601", string cp = "64000", IUnidadDeTrabajo? otra = null) =>
        new CrearClienteManejador(clientes, catalogos, bitacora, otra ?? unidad, reloj).ManejarAsync(
            new CrearCliente(
                "Aceros",
                new DatosFiscalesCapturados(rfc, "ACEROS DEL NORTE", regimen, "G03", Crear.Domicilio(cp)),
                "pagos@aceros.mx",
                "81 1234 5678"),
            default);

    private Task<Resultado<ClienteDto>> AltaSinDatosFiscales(string? nombre = "Prospecto", IUnidadDeTrabajo? otra = null) =>
        new CrearClienteManejador(clientes, catalogos, bitacora, otra ?? unidad, reloj).ManejarAsync(
            new CrearCliente(nombre, null, null, null), default);

    private Task<Resultado<ClienteDto>> Editar(
        Guid id,
        string rfc = "ABC010101AB1",
        string nombre = "ACEROS DEL NORTE",
        string cp = "64000",
        IUnidadDeTrabajo? otra = null) =>
        new EditarClienteManejador(clientes, catalogos, bitacora, otra ?? unidad, reloj).ManejarAsync(
            new EditarCliente(id, new CambiosDeCliente(
                "Aceros", new DatosFiscalesCapturados(rfc, nombre, "601", "G03", Crear.Domicilio(cp)), null, null)),
            default);

    private Task<Resultado<ClienteDto>> EditarSinDatosFiscales(Guid id, IUnidadDeTrabajo? otra = null) =>
        new EditarClienteManejador(clientes, catalogos, bitacora, otra ?? unidad, reloj).ManejarAsync(
            new EditarCliente(id, new CambiosDeCliente("Aceros", null, null, null)), default);

    private static DatosFiscalesDeClienteDto Fiscales(string nombre = "ACEROS DEL NORTE") =>
        new("ABC010101AB1", nombre, "601", "64000", "G03", Domicilio);

    private static DireccionDto Domicilio => new("Av. Constitución", "100", null, "Centro", "64000", "Monterrey", "Nuevo León");

    private Task<Resultado<SinContenido>> Baja(Guid id, IUnidadDeTrabajo? otra = null) =>
        new DesactivarClienteManejador(clientes, bitacora, otra ?? unidad).ManejarAsync(new DesactivarCliente(id), default);

    private Task<Resultado<Pagina<ClienteDto>>> Listar(string? buscar = null, string? cursor = null, int? limite = null) =>
        new ListarClientesManejador(clientes).ManejarAsync(new ListarClientes(buscar, cursor, limite), default);

    private Cliente Guardado(string rfc = "ABC010101AB1")
    {
        var cliente = Crear.Cliente(rfc);
        clientes.Agregar(cliente);
        return cliente;
    }

    private static ClienteEnBitacora EnBitacora(string nombre = "ACEROS DEL NORTE", bool activo = true) =>
        new("Aceros", Fiscales(nombre), null, null, activo);

    private void NadaSeGuardo()
    {
        Assert.Equal(0, unidad.Guardados);
        Assert.Empty(bitacora.Registros);
    }

    [Fact]
    public async Task El_alta_guarda_registra_y_regresa_el_cliente()
    {
        var dto = (await Alta()).Valor;

        var guardado = Assert.Single(clientes.Guardados);
        Assert.Equal(
            new ClienteDto(guardado.Id, "Aceros", Fiscales(), "pagos@aceros.mx", "8112345678"), dto);
        Assert.Equal(1, unidad.Guardados);
        Assert.Equal([new DateOnly(2026, 12, 31)], catalogos.Fechas.Distinct());
        Assert.Equal(
            new RegistroPedido(
                "cliente.creado",
                "cliente",
                guardado.Id,
                null,
                new ClienteEnBitacora("Aceros", Fiscales(), "pagos@aceros.mx", "8112345678", true)),
            Assert.Single(bitacora.Registros));
    }

    [Fact]
    public async Task RF_COM_01_un_cliente_sin_datos_fiscales_se_da_de_alta_sin_consultar_los_catalogos()
    {
        Guardado();

        var dto = (await AltaSinDatosFiscales()).Valor;
        Assert.True((await AltaSinDatosFiscales()).EsExito);

        Assert.Equal(new ClienteDto(clientes.Guardados[1].Id, "Prospecto", null, null, null), dto);
        Assert.Equal(new ClienteEnBitacora("Prospecto", null, null, null, true), bitacora.Registros[0].Despues);
        Assert.Equal(3, clientes.Guardados.Count);
        Assert.Empty(catalogos.Fechas);
    }

    [Fact]
    public async Task RF_COM_01_los_datos_fiscales_se_quitan_y_se_agregan_al_editar()
    {
        var cliente = Guardado();

        Assert.Null((await EditarSinDatosFiscales(cliente.Id)).Valor.DatosFiscales);
        Assert.Equal(
            new RegistroPedido(
                "cliente.editado", "cliente", cliente.Id, EnBitacora(), EnBitacora() with { DatosFiscales = null }),
            Assert.Single(bitacora.Registros));
        Assert.True((await Alta()).EsExito);

        Assert.Equal(
            new ErrorDeConflicto("Ya hay un cliente con el RFC ABC010101AB1."), (await Editar(cliente.Id)).Error);
        Assert.Equal("XYZ010101AB1", (await Editar(cliente.Id, "XYZ010101AB1")).Valor.DatosFiscales!.Rfc);
    }

    [Fact]
    public async Task Sin_rfc_un_conflicto_al_guardar_se_propaga_tal_cual()
    {
        var conflicto = new ErrorDeConflicto("El registro ya existe.");

        Assert.Equal(conflicto, (await AltaSinDatosFiscales(otra: QueFalla(conflicto))).Error);
        Assert.Equal(conflicto, (await EditarSinDatosFiscales(Guardado().Id, QueFalla(conflicto))).Error);
    }

    [Fact]
    public async Task El_alta_mal_formada_solo_consulta_el_codigo_postal()
    {
        var error = Assert.IsType<ErrorDeValidacion>((await Alta("X")).Error);

        Assert.Equal(["rfc"], error.Errores.Keys);
        Assert.Single(catalogos.Fechas);
        Assert.IsType<ErrorDeValidacion>((await Alta("X", cp: "640")).Error);
        Assert.Single(catalogos.Fechas);
        NadaSeGuardo();
    }

    [Fact]
    public async Task El_alta_con_claves_sin_vigencia_se_rechaza()
    {
        var sinCp = Assert.IsType<ErrorDeValidacion>((await Alta(regimen: "609", cp: "99999")).Error);
        var sinRegimen = Assert.IsType<ErrorDeValidacion>((await Alta(regimen: "609")).Error);

        Assert.Equal(["domicilio.codigoPostal"], sinCp.Errores.Keys);
        Assert.Equal(["regimenFiscal"], sinRegimen.Errores.Keys);
        Assert.Empty(clientes.Guardados);
        NadaSeGuardo();
    }

    [Fact]
    public async Task RF_COM_01_al_publico_en_general_le_basta_el_codigo_postal()
    {
        var dto = (await new CrearClienteManejador(clientes, catalogos, bitacora, unidad, reloj).ManejarAsync(
            new CrearCliente(
                "Mostrador",
                new DatosFiscalesCapturados(
                    Rfc.PublicoEnGeneral,
                    "PUBLICO EN GENERAL",
                    "616",
                    "S01",
                    new DireccionCapturada(null, null, null, null, "06600", null)),
                null,
                null),
            default)).Valor;

        Assert.Equal(
            new DatosFiscalesDeClienteDto(Rfc.PublicoEnGeneral, "PUBLICO EN GENERAL", "616", "06600", "S01", null),
            dto.DatosFiscales);
    }

    [Fact]
    public async Task RF_COM_02_el_alta_con_el_rfc_de_un_cliente_activo_es_conflicto()
    {
        Guardado();

        Assert.Equal(new ErrorDeConflicto("Ya hay un cliente con el RFC ABC010101AB1."), (await Alta()).Error);
        Assert.Single(clientes.Guardados);
        NadaSeGuardo();
    }

    [Fact]
    public async Task RF_COM_02_el_rfc_de_un_cliente_dado_de_baja_se_puede_volver_a_dar_de_alta()
    {
        Guardado().Desactivar();

        Assert.True((await Alta()).EsExito);
        Assert.Equal(2, clientes.Guardados.Count);
    }

    [Fact]
    public async Task RF_COM_02_si_la_base_rechaza_el_rfc_repetido_lo_explica_y_otro_error_se_propaga()
    {
        var id = Guardado("XYZ010101AB1").Id;
        var conflicto = QueFalla(new ErrorDeConflicto("El registro ya existe."));
        var otra = new ErrorDeRegla("Otra cosa.");

        Assert.Equal(new ErrorDeConflicto("Ya hay un cliente con el RFC ABC010101AB1."), (await Alta(otra: conflicto)).Error);
        clientes.Guardados.RemoveAt(1);
        Assert.Equal(otra, (await Alta(otra: QueFalla(otra))).Error);
        clientes.Guardados.RemoveAt(1);
        Assert.Equal(
            new ErrorDeConflicto("Ya hay un cliente con el RFC ABC010101AB1."), (await Editar(id, otra: conflicto)).Error);
        Assert.Equal(otra, (await Editar(id, nombre: "OTRO", otra: QueFalla(otra))).Error);
        Assert.Equal(otra, (await Baja(id, QueFalla(otra))).Error);
    }

    [Fact]
    public async Task La_edicion_guarda_y_registra_antes_y_despues()
    {
        var cliente = Guardado();

        var dto = (await Editar(cliente.Id, nombre: "ACEROS DEL SUR")).Valor;

        Assert.Equal(
            new ClienteDto(cliente.Id, "Aceros", Fiscales("ACEROS DEL SUR"), null, null), dto);
        Assert.Equal(1, unidad.Guardados);
        Assert.Equal(
            new RegistroPedido("cliente.editado", "cliente", cliente.Id, EnBitacora(), EnBitacora("ACEROS DEL SUR")),
            Assert.Single(bitacora.Registros));
    }

    [Fact]
    public async Task Editar_sin_cambios_no_guarda_ni_registra()
    {
        var cliente = Guardado();

        Assert.Equal(Fiscales(), (await Editar(cliente.Id)).Valor.DatosFiscales);
        NadaSeGuardo();
    }

    [Fact]
    public async Task La_edicion_sigue_las_reglas_del_alta()
    {
        var cliente = Guardado();
        Guardado("XYZ010101AB1");

        Assert.Equal(["rfc"], Assert.IsType<ErrorDeValidacion>((await Editar(cliente.Id, "X")).Error).Errores.Keys);
        Assert.Equal(
            ["domicilio.codigoPostal"],
            Assert.IsType<ErrorDeValidacion>((await Editar(cliente.Id, cp: "99999")).Error).Errores.Keys);
        Assert.Equal(
            new ErrorDeConflicto("Ya hay un cliente con el RFC XYZ010101AB1."),
            (await Editar(cliente.Id, "XYZ010101AB1")).Error);
        NadaSeGuardo();
    }

    [Fact]
    public async Task La_baja_es_logica_y_queda_en_la_bitacora()
    {
        var cliente = Guardado();

        Assert.Same(SinContenido.Valor, (await Baja(cliente.Id)).Valor);

        Assert.False(Assert.Single(clientes.Guardados).Activo);
        Assert.Equal(1, unidad.Guardados);
        Assert.Equal(
            new RegistroPedido("cliente.desactivado", "cliente", cliente.Id, EnBitacora(), EnBitacora(activo: false)),
            Assert.Single(bitacora.Registros));
    }

    [Fact]
    public async Task Un_cliente_que_no_existe_o_dado_de_baja_no_se_cambia()
    {
        var baja = Guardado();
        baja.Desactivar();
        var noExiste = new ErrorNoEncontrado("El cliente no existe.");

        Assert.Equal(noExiste, (await Editar(baja.Id)).Error);
        Assert.Equal(noExiste, (await Baja(baja.Id)).Error);
        Assert.Equal(noExiste, (await Editar(Guid.NewGuid())).Error);
        NadaSeGuardo();
    }

    [Fact]
    public async Task El_listado_pagina_y_busca_por_palabras_normalizadas()
    {
        var primero = Guardado();
        Guardado("XYZ010101AB1");

        var pagina = (await Listar(" Ácero  NORTE ", limite: 1)).Valor;

        Assert.Equal(["acero", "norte"], clientes.PalabrasBuscadas!);
        Assert.Equal([primero.Id], pagina.Elementos.Select(c => c.Id));
        Assert.Equal(CursorDePagina.Codificar(primero.Id), pagina.SiguienteCursor);
        Assert.Null((await Listar()).Valor.SiguienteCursor);
    }

    [Fact]
    public async Task El_listado_informa_juntos_sus_errores()
    {
        var error = Assert.IsType<ErrorDeValidacion>((await Listar(new string('a', 101), "x")).Error);

        Assert.Equal(["cursor", "buscar"], error.Errores.Keys);
        Assert.Equal(["La búsqueda no puede pasar de 100 caracteres."], error.Errores["buscar"]);
        Assert.Null(clientes.PalabrasBuscadas);
        Assert.True((await Listar(new string('a', 100))).EsExito);
    }

    [Fact]
    public async Task Los_demas_modulos_ven_tambien_los_clientes_dados_de_baja()
    {
        var consulta = new ConsultaClientes(clientes);
        var cliente = Crear.Cliente(correo: "pagos@aceros.mx");
        clientes.Agregar(cliente);
        var prospecto = Crear.SinDatosFiscales("Prospecto");
        clientes.Agregar(prospecto);
        cliente.Desactivar();

        Assert.Equal(
            new ClienteDeEmpresa(
                cliente.Id,
                "Aceros",
                new DatosFiscalesDeCliente(
                    "ABC010101AB1",
                    "ACEROS DEL NORTE",
                    "601",
                    "64000",
                    "G03",
                    new DireccionPostal("Av. Constitución", "100", null, "Centro", "64000", "Monterrey", "Nuevo León")),
                "pagos@aceros.mx",
                false),
            await consulta.ObtenerAsync(cliente.Id, default));
        Assert.Equal(
            new ClienteDeEmpresa(prospecto.Id, "Prospecto", null, null, true),
            await consulta.ObtenerAsync(prospecto.Id, default));
        Assert.Null(await consulta.ObtenerAsync(Guid.NewGuid(), default));
    }

    [Fact]
    public async Task RF_COM_07_los_demas_modulos_ven_las_direcciones_activas_la_predeterminada_primero()
    {
        var consulta = new ConsultaClientes(clientes);
        var cliente = Crear.Cliente();
        clientes.Agregar(cliente);
        var bodega = cliente.AgregarDireccion(Crear.DatosDeDireccion("Bodega"));
        var obra = cliente.AgregarDireccion(Crear.DatosDeDireccion("Obra", "Av. Juárez", paraServicio: true));
        var vieja = cliente.AgregarDireccion(Crear.DatosDeDireccion("Vieja"));
        cliente.Predeterminar(obra);
        cliente.DesactivarDireccion(vieja);

        Assert.Equal(
            [
                new DireccionDeClienteDeEmpresa(
                    obra.Id,
                    "Obra",
                    new DireccionPostal("Av. Juárez", "100", null, "Centro", "64000", "Monterrey", "Nuevo León"),
                    null,
                    null,
                    null,
                    true,
                    true,
                    true),
                new DireccionDeClienteDeEmpresa(
                    bodega.Id,
                    "Bodega",
                    new DireccionPostal("Av. Constitución", "100", null, "Centro", "64000", "Monterrey", "Nuevo León"),
                    null,
                    null,
                    null,
                    true,
                    false,
                    false),
            ],
            await consulta.ListarDireccionesAsync(cliente.Id, default));
        Assert.Empty(await consulta.ListarDireccionesAsync(Guid.NewGuid(), default));
    }
}
