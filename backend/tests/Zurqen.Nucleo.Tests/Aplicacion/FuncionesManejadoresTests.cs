using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Funciones;
using Zurqen.Nucleo.Aplicacion.Permisos;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;
using Zurqen.Nucleo.Infraestructura.Bitacora;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>RF-NUC-03 y RF-NUC-05: funciones propias de cada empresa.</summary>
public sealed class FuncionesManejadoresTests
{
    private readonly FuncionesEnMemoria funciones = new();
    private readonly AjustesEnMemoria ajustes = new();
    private readonly BitacoraEnMemoria bitacora = new();
    private readonly PermisosDisponiblesFijos disponibles = new();
    private readonly Guid empresaId = Guid.CreateVersion7();
    private UnidadDeTrabajoFalsa unidad = new();

    public FuncionesManejadoresTests() => funciones.DeSistema(empresaId);

    private Funcion Ventas => funciones.De(empresaId, Plantilla.Ventas);

    private Funcion Direccion => funciones.De(empresaId, Plantilla.Direccion);

    private Task<Resultado<MatrizDePermisosDto>> Agregar(string? nombre, Plantilla? plantilla = null) =>
        new CrearFuncionManejador(funciones, ajustes, bitacora, unidad, disponibles)
            .ManejarAsync(new CrearFuncion(nombre, plantilla), default);

    private Task<Resultado<MatrizDePermisosDto>> Renombrar(Guid id, string? nombre) =>
        new RenombrarFuncionManejador(funciones, ajustes, bitacora, unidad, disponibles)
            .ManejarAsync(new RenombrarFuncion(id, nombre), default);

    private Task<Resultado<MatrizDePermisosDto>> Eliminar(Guid id) =>
        new EliminarFuncionManejador(funciones, ajustes, bitacora, unidad, disponibles)
            .ManejarAsync(new EliminarFuncion(id), default);

    private static IEnumerable<string> Nombres(Resultado<MatrizDePermisosDto> matriz) =>
        matriz.Valor.Funciones.Select(f => f.Nombre);

    private static IEnumerable<Permiso> Concedidos(MatrizDePermisosDto matriz, string nombre) =>
        matriz.Funciones.Single(f => f.Nombre == nombre).Permisos.Where(p => p.Concedido).Select(p => p.Permiso);

    /// <summary>Lo único registrado: la acción, la función y cómo estaba y quedó.</summary>
    private void SeRegistro(string accion, Guid id, FuncionEnBitacora? antes, FuncionEnBitacora? despues)
    {
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal((accion, "funcion", id), (registro.Accion, registro.Entidad, registro.EntidadId));
        Assert.Equal(SerializadorDeBitacora.Serializar(antes), registro.Antes);
        Assert.Equal(SerializadorDeBitacora.Serializar(despues), registro.Despues);
        Assert.Equal(1, unidad.Guardados);
    }

    private void NadaSeGuardo()
    {
        Assert.Equal(0, unidad.Guardados);
        Assert.Empty(bitacora.Registros);
    }

    [Fact]
    public async Task Una_funcion_con_plantilla_empieza_con_sus_permisos()
    {
        var matriz = await Agregar("  Cobranza ", Plantilla.Administracion);

        Assert.Equal(["Ventas", "Administración", "Cobranza", "Dirección"], Nombres(matriz));
        var permisos = Concedidos(matriz.Valor, "Administración").ToList();
        Assert.NotEmpty(permisos);
        Assert.Equal(permisos, Concedidos(matriz.Valor, "Cobranza"));
        var nueva = funciones.Guardadas.Single(f => f.Nombre == "Cobranza");
        Assert.Equal(["empresa"], funciones.Bloqueos);
        SeRegistro("funcion.creada", nueva.Id, null, new FuncionEnBitacora(nueva.Id, "Cobranza", permisos, false));
    }

    [Fact]
    public async Task Sin_plantilla_empieza_sin_permisos()
    {
        var matriz = await Agregar("Almacén");

        Assert.Equal(["Ventas", "Administración", "Dirección", "Almacén"], Nombres(matriz));
        Assert.Empty(Concedidos(matriz.Valor, "Almacén"));
    }

    [Fact]
    public async Task No_se_agrega_otra_Direccion_ni_una_sin_nombre()
    {
        var direccion = Assert.IsType<ErrorDeValidacion>((await Agregar("Gerencia", Plantilla.Direccion)).Error);
        var sinNombre = Assert.IsType<ErrorDeValidacion>((await Agregar(" ")).Error);

        Assert.Equal([MensajesDeFunciones.DireccionEsUnica], direccion.Errores["plantilla"]);
        Assert.Equal([MensajesDeFunciones.NombreRequerido], sinNombre.Errores["nombre"]);
        Assert.Equal(3, funciones.Guardadas.Count);
        NadaSeGuardo();
    }

    [Fact]
    public async Task El_nombre_no_se_repite_aunque_cambien_mayusculas_o_acentos()
    {
        var error = Assert.IsType<ErrorDeConflicto>((await Agregar("ADMINISTRACION")).Error);

        Assert.Equal("Ya hay una función que se llama Administración.", error.Mensaje);
        Assert.Equal(3, funciones.Guardadas.Count);
        NadaSeGuardo();
    }

    [Fact]
    public async Task Renombrar_conserva_sus_permisos_y_registra_antes_y_despues()
    {
        ajustes.Agregar(AjusteDePermiso.Crear(Ventas.Id, PermisosDelNucleo.VerFacturas, true));

        var matriz = await Renombrar(Ventas.Id, " Mostrador ");

        Assert.Equal(["Mostrador", "Administración", "Dirección"], Nombres(matriz));
        Permiso[] permisos = [PermisosDelNucleo.VerFacturas];
        Assert.Equal(permisos, Concedidos(matriz.Valor, "Mostrador"));
        Assert.Equal(["empresa"], funciones.Bloqueos);
        SeRegistro(
            "funcion.renombrada",
            Ventas.Id,
            new FuncionEnBitacora(Ventas.Id, "Ventas", permisos, false),
            new FuncionEnBitacora(Ventas.Id, "Mostrador", permisos, false));
    }

    [Fact]
    public async Task Renombrar_con_el_mismo_nombre_no_guarda_y_puede_cambiar_solo_mayusculas()
    {
        Assert.True((await Renombrar(Ventas.Id, "Ventas ")).EsExito);
        NadaSeGuardo();

        Assert.Contains("VENTAS", Nombres(await Renombrar(Ventas.Id, "VENTAS")));
        Assert.Equal(1, unidad.Guardados);
    }

    [Fact]
    public async Task Renombrar_rechaza_nombres_repetidos_o_invalidos_y_a_Direccion()
    {
        Assert.Equal(new ErrorDeRegla(MensajesDeFunciones.DireccionNoSeRenombra), (await Renombrar(Direccion.Id, "Jefes")).Error);
        Assert.IsType<ErrorDeValidacion>((await Renombrar(Ventas.Id, "")).Error);
        Assert.Equal(new ErrorNoEncontrado("La función no existe."), (await Renombrar(Guid.NewGuid(), "Otra")).Error);
        Assert.Equal(
            new ErrorDeConflicto("Ya hay una función que se llama Dirección."),
            (await Renombrar(Ventas.Id, "direccion")).Error);
        NadaSeGuardo();
    }

    [Fact]
    public async Task Eliminar_una_funcion_que_nadie_tiene_registra_los_permisos_que_tenia()
    {
        var id = Ventas.Id;
        ajustes.Agregar(AjusteDePermiso.Crear(id, PermisosDelNucleo.VerFacturas, true));

        var matriz = await Eliminar(id);

        Assert.Equal(["Administración", "Dirección"], Nombres(matriz));
        Assert.DoesNotContain(funciones.Guardadas, f => f.Id == id);
        Assert.Equal(["empresa", id.ToString()], funciones.Bloqueos);
        SeRegistro(
            "funcion.eliminada", id, new FuncionEnBitacora(id, "Ventas", [PermisosDelNucleo.VerFacturas], false), null);
    }

    [Theory]
    [InlineData(1, "Una persona tiene esta función, contando a las desactivadas. Cámbiales la función en Usuarios antes de eliminarla.")]
    [InlineData(2, "2 personas tienen esta función, contando a las desactivadas. Cámbiales la función en Usuarios antes de eliminarla.")]
    public async Task No_se_elimina_una_funcion_que_alguien_tiene(int personas, string mensaje)
    {
        funciones.Personas[Ventas.Id] = personas;

        Assert.Equal(new ErrorDeRegla(mensaje), (await Eliminar(Ventas.Id)).Error);

        Assert.Equal(3, funciones.Guardadas.Count);
        NadaSeGuardo();
    }

    [Fact]
    public async Task No_se_elimina_Direccion_ni_una_que_no_existe()
    {
        Assert.Equal(new ErrorDeRegla(MensajesDeFunciones.DireccionNoSeElimina), (await Eliminar(Direccion.Id)).Error);
        Assert.Equal(new ErrorNoEncontrado("La función no existe."), (await Eliminar(Guid.NewGuid())).Error);
        NadaSeGuardo();
    }

    [Fact]
    public async Task Un_error_al_guardar_se_propaga()
    {
        var conflicto = new ErrorDeConflicto("Otra persona lo cambió.");
        unidad = new UnidadDeTrabajoFalsa(Resultado.Fallo(conflicto));

        Assert.Equal(conflicto, (await Agregar("Almacén")).Error);
        Assert.Equal(conflicto, (await Renombrar(Ventas.Id, "Mostrador")).Error);
        Assert.Equal(conflicto, (await Eliminar(Ventas.Id)).Error);
    }
}
