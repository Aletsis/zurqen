using Zurqen.Comercial.Aplicacion.Clientes;
using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Comercial.Tests.Soporte;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Tests.Aplicacion;

/// <summary>RF-COM-07 y RF-NUC-05: las direcciones de entrega o servicio de un cliente.</summary>
public sealed class DireccionesManejadoresTests
{
    private readonly ClientesEnMemoria clientes = new();
    private readonly CatalogosFalsos catalogos = new();
    private readonly BitacoraEnMemoria bitacora = new();
    private readonly UnidadDeTrabajoFalsa unidad = new();
    private readonly RelojFijo reloj = new(new DateTimeOffset(2027, 1, 1, 5, 0, 0, TimeSpan.Zero));
    private readonly Cliente cliente = Crear.Cliente();

    public DireccionesManejadoresTests() => clientes.Agregar(cliente);

    private static DireccionDeClienteCapturada Capturada(
        string? nombre = "Bodega", string cp = "64000", string? telefono = "81 1234 5678") =>
        new(nombre, Crear.Domicilio(cp), " Portón azul ", "Ana", telefono, true, false);

    private static DireccionDto Monterrey =>
        new("Av. Constitución", "100", null, "Centro", "64000", "Monterrey", "Nuevo León");

    private static UnidadDeTrabajoFalsa QueFalla(Error error) => new(Resultado.Fallo(error));

    private Task<Resultado<DireccionDeClienteDto>> Agregar(
        DireccionDeClienteCapturada? datos = null, Guid? clienteId = null, IUnidadDeTrabajo? otra = null) =>
        new AgregarDireccionDeClienteManejador(clientes, catalogos, bitacora, otra ?? unidad, reloj).ManejarAsync(
            new AgregarDireccionDeCliente(clienteId ?? cliente.Id, datos ?? Capturada()), default);

    private Task<Resultado<DireccionDeClienteDto>> Editar(
        Guid direccionId, DireccionDeClienteCapturada? datos = null, Guid? clienteId = null, IUnidadDeTrabajo? otra = null) =>
        new EditarDireccionDeClienteManejador(clientes, catalogos, bitacora, otra ?? unidad, reloj).ManejarAsync(
            new EditarDireccionDeCliente(clienteId ?? cliente.Id, direccionId, datos ?? Capturada()), default);

    private Task<Resultado<SinContenido>> Predeterminar(Guid direccionId, Guid? clienteId = null, IUnidadDeTrabajo? otra = null) =>
        new PredeterminarDireccionDeClienteManejador(clientes, bitacora, otra ?? unidad).ManejarAsync(
            new PredeterminarDireccionDeCliente(clienteId ?? cliente.Id, direccionId), default);

    private Task<Resultado<SinContenido>> Desactivar(Guid direccionId, Guid? clienteId = null, IUnidadDeTrabajo? otra = null) =>
        new DesactivarDireccionDeClienteManejador(clientes, bitacora, otra ?? unidad).ManejarAsync(
            new DesactivarDireccionDeCliente(clienteId ?? cliente.Id, direccionId), default);

    private Task<Resultado<IReadOnlyList<DireccionDeClienteDto>>> Listar(Guid? clienteId = null) =>
        new ListarDireccionesDeClienteManejador(clientes).ManejarAsync(
            new ListarDireccionesDeCliente(clienteId ?? cliente.Id), default);

    private DireccionDeCliente Agregada(string nombre)
    {
        var direccion = cliente.AgregarDireccion(Crear.DatosDeDireccion(nombre));
        return direccion;
    }

    private static DireccionDeClienteEnBitacora EnBitacora(
        Guid clienteId, string nombre, bool predeterminada, bool activa = true) =>
        new(clienteId, nombre, Monterrey, null, null, null, true, false, predeterminada, activa);

    private void NadaSeGuardo()
    {
        Assert.Equal(0, unidad.Guardados);
        Assert.Empty(bitacora.Registros);
    }

    [Fact]
    public async Task Agregar_guarda_registra_y_la_primera_queda_predeterminada()
    {
        var dto = (await Agregar()).Valor;
        var segunda = (await Agregar(Capturada("Obra"))).Valor;

        var nueva = Assert.Single(clientes.DireccionesAgregadas, d => d.Id == dto.Id);
        Assert.Equal(
            new DireccionDeClienteDto(nueva.Id, "Bodega", Monterrey, "Portón azul", "Ana", "8112345678", true, false, true),
            dto);
        Assert.False(segunda.Predeterminada);
        Assert.Equal(2, unidad.Guardados);
        Assert.Equal(
            new RegistroPedido(
                "direccion_de_cliente.creada",
                "direccion_de_cliente",
                nueva.Id,
                null,
                new DireccionDeClienteEnBitacora(
                    cliente.Id, "Bodega", Monterrey, "Portón azul", "Ana", "8112345678", true, false, true, true)),
            bitacora.Registros[0]);
        Assert.Equal([new DateOnly(2026, 12, 31)], catalogos.Fechas.Distinct());
    }

    [Fact]
    public async Task Los_datos_invalidos_no_guardan_y_sus_errores_van_por_campo()
    {
        var error = Assert.IsType<ErrorDeValidacion>(
            (await Agregar(new DireccionDeClienteCapturada(null, null, null, null, null, false, false))).Error);

        Assert.Equal(
            [
                "nombre", "direccion.calle", "direccion.numeroExterior", "direccion.colonia", "direccion.codigoPostal",
                "direccion.municipio", "paraEntrega",
            ],
            error.Errores.Keys);
        Assert.Empty(catalogos.Fechas);
        Assert.Equal(
            ["El código postal 99999 no está vigente en el catálogo del SAT."],
            Assert.IsType<ErrorDeValidacion>((await Agregar(Capturada(cp: "99999"))).Error).Errores["direccion.codigoPostal"]);
        Assert.Equal(
            ["telefono"],
            Assert.IsType<ErrorDeValidacion>((await Editar(Agregada("Obra").Id, Capturada(telefono: "1"))).Error)
                .Errores.Keys);
        NadaSeGuardo();
        Assert.Empty(clientes.DireccionesAgregadas);
    }

    [Fact]
    public async Task Un_cliente_dado_de_baja_o_de_otra_empresa_no_cambia()
    {
        var direccion = Agregada("Bodega");
        var otro = Guid.NewGuid();
        var noExiste = new ErrorNoEncontrado("El cliente no existe.");

        Assert.Equal(noExiste, (await Agregar(clienteId: otro)).Error);
        Assert.Equal(noExiste, (await Editar(direccion.Id, clienteId: otro)).Error);
        Assert.Equal(noExiste, (await Predeterminar(direccion.Id, otro)).Error);
        Assert.Equal(noExiste, (await Desactivar(direccion.Id, otro)).Error);
        Assert.Equal(noExiste, (await Listar(otro)).Error);
        cliente.Desactivar();
        Assert.Equal(noExiste, (await Agregar()).Error);
        Assert.Equal(noExiste, (await Editar(direccion.Id)).Error);
        Assert.Single((await Listar()).Valor);
        NadaSeGuardo();
    }

    [Fact]
    public async Task Una_direccion_dada_de_baja_o_de_otro_cliente_no_existe()
    {
        var baja = Agregada("Baja");
        cliente.DesactivarDireccion(baja);
        var ajena = Crear.Cliente("XYZ010101AB1").AgregarDireccion(Crear.DatosDeDireccion("Ajena"));
        var noExiste = new ErrorNoEncontrado("La dirección no existe.");

        foreach (var id in new[] { baja.Id, ajena.Id })
        {
            Assert.Equal(noExiste, (await Editar(id)).Error);
            Assert.Equal(noExiste, (await Predeterminar(id)).Error);
            Assert.Equal(noExiste, (await Desactivar(id)).Error);
        }

        NadaSeGuardo();
    }

    [Fact]
    public async Task Editar_registra_antes_y_despues_y_sin_cambios_no_guarda()
    {
        var bodega = Agregada("Bodega");
        var sinCambios = new DireccionDeClienteCapturada("Bodega", Crear.Domicilio(), null, null, null, true, false);

        Assert.Equal(
            new DireccionDeClienteDto(bodega.Id, "Bodega", Monterrey, null, null, null, true, false, true),
            (await Editar(bodega.Id, sinCambios)).Valor);
        NadaSeGuardo();

        var dto = (await Editar(bodega.Id, Capturada("Bodega norte"))).Valor;

        Assert.Equal(("Bodega norte", "8112345678"), (dto.Nombre, dto.Telefono));
        Assert.Equal(
            new RegistroPedido(
                "direccion_de_cliente.editada",
                "direccion_de_cliente",
                bodega.Id,
                EnBitacora(cliente.Id, "Bodega", true),
                new DireccionDeClienteEnBitacora(
                    cliente.Id, "Bodega norte", Monterrey, "Portón azul", "Ana", "8112345678", true, false, true, true)),
            Assert.Single(bitacora.Registros));
        Assert.Equal(1, unidad.Guardados);
    }

    [Fact]
    public async Task Predeterminar_registra_el_cambio_y_si_ya_lo_era_no_guarda()
    {
        var bodega = Agregada("Bodega");
        var obra = Agregada("Obra");

        Assert.True((await Predeterminar(bodega.Id)).EsExito);
        NadaSeGuardo();
        Assert.True((await Predeterminar(obra.Id)).EsExito);

        Assert.Equal(obra.Id, cliente.DireccionPredeterminadaId);
        Assert.Equal(
            new RegistroPedido(
                "direccion_de_cliente.predeterminada",
                "direccion_de_cliente",
                obra.Id,
                EnBitacora(cliente.Id, "Obra", false),
                EnBitacora(cliente.Id, "Obra", true)),
            Assert.Single(bitacora.Registros));
        Assert.Equal(["Obra", "Bodega"], (await Listar()).Valor.Select(d => d.Nombre));
    }

    [Fact]
    public async Task Desactivar_la_predeterminada_registra_tambien_la_que_toma_su_lugar()
    {
        var bodega = Agregada("Bodega");
        var obra = Agregada("Obra");

        Assert.True((await Desactivar(bodega.Id)).EsExito);

        Assert.Equal(
            [
                new RegistroPedido(
                    "direccion_de_cliente.desactivada",
                    "direccion_de_cliente",
                    bodega.Id,
                    EnBitacora(cliente.Id, "Bodega", true),
                    EnBitacora(cliente.Id, "Bodega", false, activa: false)),
                new RegistroPedido(
                    "direccion_de_cliente.predeterminada",
                    "direccion_de_cliente",
                    obra.Id,
                    EnBitacora(cliente.Id, "Obra", false),
                    EnBitacora(cliente.Id, "Obra", true)),
            ],
            bitacora.Registros);
        Assert.Equal(1, unidad.Guardados);
        Assert.Equal([obra.Id], (await Listar()).Valor.Select(d => d.Id));
    }

    [Fact]
    public async Task Desactivar_otra_solo_registra_esa()
    {
        Agregada("Bodega");
        var obra = Agregada("Obra");

        Assert.True((await Desactivar(obra.Id)).EsExito);

        Assert.Equal("direccion_de_cliente.desactivada", Assert.Single(bitacora.Registros).Accion);
    }

    [Fact]
    public async Task Si_no_se_pudo_guardar_regresa_el_error()
    {
        var bodega = Agregada("Bodega");
        var obra = Agregada("Obra");
        var falla = new ErrorDeConflicto("Otro cambio llegó antes.");

        Assert.Equal(falla, (await Agregar(otra: QueFalla(falla))).Error);
        Assert.Equal(falla, (await Editar(bodega.Id, Capturada("Otra"), otra: QueFalla(falla))).Error);
        Assert.Equal(falla, (await Predeterminar(obra.Id, otra: QueFalla(falla))).Error);
        Assert.Equal(falla, (await Desactivar(obra.Id, otra: QueFalla(falla))).Error);
    }
}
