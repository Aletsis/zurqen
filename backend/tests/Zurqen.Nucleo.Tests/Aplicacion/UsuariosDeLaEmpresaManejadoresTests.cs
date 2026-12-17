using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>RF-NUC-03, RF-NUC-05 y RF-NUC-11 (S1, PRs 7 y 10): Configuración › Usuarios.</summary>
public sealed class UsuariosDeLaEmpresaManejadoresTests
{
    private const string Temporal = "temp-oral-1234-abcd";

    /// <summary>Así quedan los acentos en el JSON de la bitácora.</summary>
    private const string DireccionEnJson = "Direcci\\u00F3n";

    private const string AdministracionEnJson = "Administraci\\u00F3n";

    private readonly Empresa empresa = Crear.Empresa();
    private readonly EmpresasEnMemoria empresas = new();
    private readonly Guid empresaId;
    private readonly UsuariosEnMemoria usuarios = new();
    private readonly MembresiasEnMemoria membresias = new();
    private readonly BitacoraEnMemoria bitacora = new();
    private UnidadDeTrabajoFalsa unidad = new();

    /// <summary>Quien hace los cambios: Dirección.</summary>
    private readonly Usuario ana;

    private readonly Usuario beto;

    public UsuariosDeLaEmpresaManejadoresTests()
    {
        empresaId = empresa.Id;
        empresas.Agregar(empresa);
        membresias.Usuarios = usuarios;
        membresias.Funciones.EmpresaActiva = empresaId;
        ana = Persona("ana@empresa.mx", Plantilla.Direccion);
        beto = Persona("beto@empresa.mx", Plantilla.Ventas);
        Quien = ana.Id;
    }

    private Guid? Quien { get; set; }

    private Funcion Ventas => membresias.Funciones.De(empresaId, Plantilla.Ventas);

    private Funcion Administracion => membresias.Funciones.De(empresaId, Plantilla.Administracion);

    private Funcion Direccion => membresias.Funciones.De(empresaId, Plantilla.Direccion);

    private Usuario Persona(string correo, params Plantilla[] funciones) => Persona(correo, empresaId, funciones);

    private Usuario Persona(string correo, Guid empresa, params Plantilla[] funciones)
    {
        var usuario = Crear.Usuario(correo);
        usuarios.Agregar(usuario);
        membresias.Agregar(empresa, usuario.Id, funciones);
        return usuario;
    }

    private Membresia MembresiaDe(Usuario usuario) =>
        membresias.Guardadas.Single(m => m.UsuarioId == usuario.Id && m.EmpresaId == empresaId);

    private PersonasDeLaEmpresa Personas()
    {
        var contexto = new ContextoFijo(empresaId, Quien);
        return new PersonasDeLaEmpresa(contexto, contexto, usuarios, membresias, membresias.Funciones, empresas);
    }

    private static void EsRegla(string mensaje, Resultado resultado) =>
        Assert.Equal(mensaje, Assert.IsType<ErrorDeRegla>(resultado.Error).Mensaje);

    private static void EsValidacion(string campo, string mensaje, Resultado resultado) =>
        Assert.Equal([mensaje], Assert.IsType<ErrorDeValidacion>(resultado.Error).Errores[campo]);

    private void NadaCambio()
    {
        Assert.Equal(0, unidad.Guardados);
        Assert.Empty(bitacora.Registros);
    }

    // ---- Listar y obtener ----

    [Fact]
    public async Task Lista_solo_las_personas_de_la_empresa_con_sus_funciones_en_orden_y_si_estan_activas()
    {
        var carla = Persona("carla@empresa.mx", Plantilla.Direccion, Plantilla.Ventas);
        MembresiaDe(carla).Desactivar();
        MembresiaDe(beto).CambiarNumeroDeEmpleado(NumeroDeEmpleado.Crear("E-2", false).Valor);
        Persona("de-otra@empresa.mx", Guid.CreateVersion7(), Plantilla.Ventas);

        var pagina = (await new ListarUsuariosManejador(membresias, Personas())
            .ManejarAsync(new ListarUsuarios(null, null), default)).Valor;

        Assert.Null(pagina.SiguienteCursor);
        Assert.Equal(
            new UsuarioDeEmpresaDto[]
            {
                new UsuarioDeEmpresaDto(ana.Id, "Ana", "López", null, "Ana López", null, "ana@empresa.mx", true,
                    [new FuncionAsignadaDto(Direccion.Id, "Dirección")], false, false),
                new UsuarioDeEmpresaDto(beto.Id, "Ana", "López", null, "Ana López", "E-2", "beto@empresa.mx", true,
                    [new FuncionAsignadaDto(Ventas.Id, "Ventas")], false, false),
                new UsuarioDeEmpresaDto(carla.Id, "Ana", "López", null, "Ana López", null, "carla@empresa.mx", false,
                    [new FuncionAsignadaDto(Ventas.Id, "Ventas"), new FuncionAsignadaDto(Direccion.Id, "Dirección")],
                    false, false),
            }.OrderBy(u => u.Id),
            pagina.Elementos,
            new ComparadorDeDtos());
    }

    [Fact]
    public async Task Lista_por_paginas_con_cursor()
    {
        var manejador = new ListarUsuariosManejador(membresias, Personas());

        var primera = (await manejador.ManejarAsync(new ListarUsuarios(null, 1), default)).Valor;
        var segunda = (await manejador.ManejarAsync(new ListarUsuarios(primera.SiguienteCursor, 1), default)).Valor;

        var enOrden = new[] { ana.Id, beto.Id }.Order().ToList();
        Assert.Equal([enOrden[0]], primera.Elementos.Select(u => u.Id));
        Assert.NotNull(primera.SiguienteCursor);
        Assert.Equal([enOrden[1]], segunda.Elementos.Select(u => u.Id));
        Assert.Null(segunda.SiguienteCursor);
    }

    [Fact]
    public async Task Un_cursor_invalido_es_un_error_de_validacion()
    {
        var resultado = await new ListarUsuariosManejador(membresias, Personas())
            .ManejarAsync(new ListarUsuarios("no-es-cursor", null), default);

        EsValidacion("cursor", "El cursor no es válido.", resultado);
    }

    [Fact]
    public async Task Obtiene_a_una_persona_de_la_empresa()
    {
        var persona = (await new ObtenerUsuarioManejador(Personas())
            .ManejarAsync(new ObtenerUsuario(beto.Id), default)).Valor;

        Assert.Equal(("beto@empresa.mx", true), (persona.Correo, persona.Activo));
    }

    [Fact]
    public async Task Una_persona_de_otra_empresa_no_existe_para_esta()
    {
        var deOtra = Persona("de-otra@empresa.mx", Guid.CreateVersion7(), Plantilla.Ventas);

        var resultado = await new ObtenerUsuarioManejador(Personas())
            .ManejarAsync(new ObtenerUsuario(deOtra.Id), default);

        Assert.Equal(MensajesDeUsuarios.NoExiste, Assert.IsType<ErrorNoEncontrado>(resultado.Error).Mensaje);
    }

    [Fact]
    public async Task Sin_la_fila_de_la_persona_tampoco_existe()
    {
        usuarios.Guardados.Remove(beto);

        var resultado = await new ObtenerUsuarioManejador(Personas()).ManejarAsync(new ObtenerUsuario(beto.Id), default);

        Assert.IsType<ErrorNoEncontrado>(resultado.Error);
    }

    [Fact]
    public async Task Lista_las_funciones_asignables_de_la_empresa_y_marca_Direccion()
    {
        membresias.Funciones.De(Guid.CreateVersion7(), Plantilla.Ventas);

        var funciones = (await new ListarFuncionesAsignablesManejador(Personas())
            .ManejarAsync(new ListarFuncionesAsignables(), default)).Valor;

        Assert.Equal(
            [
                new FuncionAsignableDto(Ventas.Id, "Ventas", false),
                new FuncionAsignableDto(Administracion.Id, "Administración", false),
                new FuncionAsignableDto(Direccion.Id, "Dirección", true),
            ],
            funciones);
    }

    // ---- Alta ----

    private CrearUsuarioManejador Alta() =>
        new(Personas(), usuarios, membresias, new ContrasenasFalsas(), new GeneradorFijo(), bitacora, unidad);

    [Fact]
    public async Task Da_de_alta_con_contrasena_temporal_y_lo_registra_sin_la_contrasena()
    {
        var creado = (await Alta().ManejarAsync(
            new CrearUsuario(
                " Carla@Empresa.MX ", " Carla  Sofía ", " Ruiz ", " ", " e-07 ",
                [Administracion.Id, Ventas.Id, Ventas.Id]),
            default)).Valor;

        var usuario = usuarios.Guardados.Single(u => u.Id == creado.Usuario.Id);
        var dto = creado.Usuario;
        Assert.Equal(Temporal, creado.ContrasenaTemporal);
        Assert.Equal(("carla@empresa.mx", true), (dto.Correo, dto.Activo));
        Assert.Equal(
            ("Carla Sofía", "Ruiz", (string?)null, "Carla Sofía Ruiz", (string?)"E-07"),
            (dto.Nombre, dto.ApellidoPaterno, dto.ApellidoMaterno, dto.NombreCompleto, dto.NumeroDeEmpleado));
        Assert.True(dto.DebeCambiarContrasena);
        Assert.Equal(["Ventas", "Administración"], dto.Funciones.Select(f => f.Nombre));
        Assert.Equal($"cifrada:{Temporal}", usuario.HashDeContrasena);
        Assert.Equal(new[] { Ventas.Id, Administracion.Id }.Order(), membresias.Guardadas.Last().FuncionIds);
        Assert.Equal(usuario.Id, membresias.Guardadas.Last().UsuarioId);
        Assert.Equal("E-07", membresias.Guardadas.Last().NumeroDeEmpleado?.Valor);
        Assert.Equal([Direccion.Id], membresias.Bloqueos);
        Assert.Equal(1, unidad.Guardados);
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal(("usuario.creado", "usuario", (Guid?)usuario.Id), (registro.Accion, registro.Entidad, registro.EntidadId));
        Assert.Null(registro.Antes);
        Assert.Equal(
            $$"""{"id":"{{usuario.Id}}","nombre":"Carla Sof\u00EDa","apellidoPaterno":"Ruiz","numeroDeEmpleado":"E-07","correo":"carla@empresa.mx","activo":true,"funciones":[{"id":"{{Ventas.Id}}","nombre":"Ventas"},{"id":"{{Administracion.Id}}","nombre":"{{AdministracionEnJson}}"}]}""",
            registro.Despues);
    }

    [Fact]
    public async Task Sin_numero_de_empleado_se_da_de_alta_si_la_empresa_no_lo_exige()
    {
        var creado = (await Alta().ManejarAsync(
            new CrearUsuario("carla@empresa.mx", "Carla", "Ruiz", "Soto", "", [Ventas.Id]), default)).Valor;

        Assert.Null(creado.Usuario.NumeroDeEmpleado);
        Assert.Equal("Carla Ruiz Soto", creado.Usuario.NombreCompleto);
        Assert.Null(membresias.Guardadas.Last().NumeroDeEmpleado);
    }

    [Fact]
    public async Task Si_la_empresa_exige_el_numero_de_empleado_no_se_da_de_alta_sin_el()
    {
        empresa.ExigirNumeroDeEmpleado(true);

        var error = Assert.IsType<ErrorDeValidacion>((await Alta().ManejarAsync(
            new CrearUsuario("carla@empresa.mx", "Carla", "", null, " ", [Ventas.Id]), default)).Error);

        Assert.Equal(["apellidoPaterno", "numeroDeEmpleado"], error.Errores.Keys);
        Assert.Equal([MensajesDeUsuarios.NumeroDeEmpleadoObligatorio], error.Errores["numeroDeEmpleado"]);
        Assert.Empty(membresias.Bloqueos);
        NadaCambio();
    }

    [Fact]
    public async Task Un_numero_de_empleado_que_ya_tiene_otra_persona_de_la_empresa_responde_conflicto()
    {
        MembresiaDe(beto).CambiarNumeroDeEmpleado(NumeroDeEmpleado.Crear("E-07", false).Valor);
        MembresiaDe(beto).Desactivar();

        var resultado = await Alta().ManejarAsync(
            new CrearUsuario("carla@empresa.mx", "Carla", "Ruiz", null, "e-07", [Ventas.Id]), default);

        Assert.Equal(
            MensajesDeUsuarios.NumeroDeEmpleadoRepetido, Assert.IsType<ErrorDeConflicto>(resultado.Error).Mensaje);
        Assert.Equal(2, usuarios.Guardados.Count);
        NadaCambio();
    }

    [Fact]
    public async Task El_mismo_numero_de_empleado_en_otra_empresa_no_es_conflicto()
    {
        var deOtra = Persona("de-otra@empresa.mx", Guid.CreateVersion7(), Plantilla.Ventas);
        membresias.Guardadas.Single(m => m.UsuarioId == deOtra.Id)
            .CambiarNumeroDeEmpleado(NumeroDeEmpleado.Crear("E-07", false).Valor);

        var resultado = await Alta().ManejarAsync(
            new CrearUsuario("carla@empresa.mx", "Carla", "Ruiz", null, "E-07", [Ventas.Id]), default);

        Assert.True(resultado.EsExito);
    }

    [Fact]
    public async Task Informa_juntos_los_errores_de_la_persona_y_de_las_funciones()
    {
        var error = Assert.IsType<ErrorDeValidacion>((await Alta().ManejarAsync(
            new CrearUsuario("no-es-correo", "Carla", null, null, null, []), default)).Error);

        Assert.Equal(["correo", "apellidoPaterno", "funciones"], error.Errores.Keys);
        Assert.Equal(["Elige al menos una función."], error.Errores["funciones"]);
        Assert.Empty(membresias.Bloqueos);
        NadaCambio();
    }

    [Fact]
    public async Task Sin_lista_de_funciones_se_pide_elegir_una()
    {
        EsValidacion("funciones", "Elige al menos una función.",
            await Alta().ManejarAsync(new CrearUsuario("carla@empresa.mx", "Carla", "Ruiz", null, null, null), default));
    }

    [Fact]
    public async Task Solo_un_error_de_la_persona_tambien_detiene_el_alta()
    {
        EsValidacion("nombre", "El nombre es obligatorio y admite hasta 200 caracteres.",
            await Alta().ManejarAsync(new CrearUsuario("carla@empresa.mx", " ", "Ruiz", null, null, [Ventas.Id]), default));
        NadaCambio();
    }

    [Fact]
    public async Task Una_funcion_de_otra_empresa_no_se_puede_asignar()
    {
        var deOtra = membresias.Funciones.De(Guid.CreateVersion7(), Plantilla.Ventas);

        EsValidacion("funciones", "Una de las funciones no existe.", await Alta().ManejarAsync(
            new CrearUsuario("carla@empresa.mx", "Carla", "Ruiz", null, null, [Ventas.Id, deOtra.Id]), default));
        NadaCambio();
    }

    [Fact]
    public async Task Sin_Direccion_no_se_da_de_alta_a_alguien_de_Direccion()
    {
        Quien = beto.Id;

        EsRegla(MensajesDeUsuarios.SoloDireccion, await Alta().ManejarAsync(
            new CrearUsuario("carla@empresa.mx", "Carla", "Ruiz", null, null, [Direccion.Id]), default));
        Assert.Equal(2, usuarios.Guardados.Count);
        NadaCambio();
    }

    [Fact]
    public async Task Sin_Direccion_se_da_de_alta_a_alguien_sin_Direccion()
    {
        Quien = beto.Id;

        var creado = await Alta().ManejarAsync(new CrearUsuario("carla@empresa.mx", "Carla", "Ruiz", null, null, [Ventas.Id]), default);

        Assert.True(creado.EsExito);
    }

    [Fact]
    public async Task Un_correo_que_ya_existe_responde_conflicto_sin_decir_donde()
    {
        Persona("carla@empresa.mx", Guid.CreateVersion7(), Plantilla.Direccion);

        var resultado = await Alta().ManejarAsync(new CrearUsuario("CARLA@empresa.mx", "Carla", "Ruiz", null, null, [Ventas.Id]), default);

        Assert.Equal(MensajesDeUsuarios.CorreoRegistrado, Assert.IsType<ErrorDeConflicto>(resultado.Error).Mensaje);
        NadaCambio();
    }

    [Fact]
    public async Task Un_conflicto_al_guardar_es_otra_alta_simultanea_con_el_mismo_correo_o_numero()
    {
        unidad = new UnidadDeTrabajoFalsa(new ErrorDeConflicto("El registro ya existe."));

        var resultado = await Alta().ManejarAsync(new CrearUsuario("carla@empresa.mx", "Carla", "Ruiz", null, null, [Ventas.Id]), default);

        Assert.Equal(MensajesDeUsuarios.AltaSimultanea, Assert.IsType<ErrorDeConflicto>(resultado.Error).Mensaje);
    }

    [Fact]
    public async Task Otro_error_al_guardar_el_alta_se_regresa_tal_cual()
    {
        var falla = new ErrorDeRegla("Falla inesperada.");
        unidad = new UnidadDeTrabajoFalsa(falla);

        var resultado = await Alta().ManejarAsync(new CrearUsuario("carla@empresa.mx", "Carla", "Ruiz", null, null, [Ventas.Id]), default);

        Assert.Same(falla, resultado.Error);
    }

    // ---- Editar datos y funciones ----

    private EditarUsuarioManejador Editar() => new(Personas(), bitacora, unidad);

    /// <summary>Los datos de Beto tal como están, con las funciones indicadas.</summary>
    private EditarUsuario Funciones(Usuario persona, params Guid[] funciones) =>
        new(persona.Id, persona.Nombre, persona.ApellidoPaterno, persona.ApellidoMaterno,
            MembresiaDe(persona).NumeroDeEmpleado?.Valor, funciones);

    [Fact]
    public async Task Edita_nombre_numero_y_funciones_y_lo_registra_con_antes_y_despues()
    {
        var resultado = (await Editar().ManejarAsync(
            new EditarUsuario(beto.Id, " Alberto ", " Gómez ", " Paz ", " e-9 ", [Administracion.Id, Direccion.Id]),
            default)).Valor;

        Assert.Equal(
            ("Alberto", "Gómez", (string?)"Paz", "Alberto Gómez Paz", (string?)"E-9"),
            (resultado.Nombre, resultado.ApellidoPaterno, resultado.ApellidoMaterno, resultado.NombreCompleto,
                resultado.NumeroDeEmpleado));
        Assert.Equal("Alberto Gómez Paz", beto.NombreCompleto);
        Assert.Equal("E-9", MembresiaDe(beto).NumeroDeEmpleado?.Valor);
        Assert.Equal(["Administración", "Dirección"], resultado.Funciones.Select(f => f.Nombre));
        Assert.Equal(new[] { Administracion.Id, Direccion.Id }.Order(), MembresiaDe(beto).FuncionIds);
        Assert.Equal([Direccion.Id], membresias.Bloqueos);
        Assert.Equal(1, unidad.Guardados);
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal(("usuario.editado", "usuario", (Guid?)beto.Id), (registro.Accion, registro.Entidad, registro.EntidadId));
        Assert.Equal(
            $$"""{"id":"{{beto.Id}}","nombre":"Ana","apellidoPaterno":"L\u00F3pez","correo":"beto@empresa.mx","activo":true,"funciones":[{"id":"{{Ventas.Id}}","nombre":"Ventas"}]}""",
            registro.Antes);
        Assert.Equal(
            $$"""{"id":"{{beto.Id}}","nombre":"Alberto","apellidoPaterno":"G\u00F3mez","apellidoMaterno":"Paz","numeroDeEmpleado":"E-9","correo":"beto@empresa.mx","activo":true,"funciones":[{"id":"{{Administracion.Id}}","nombre":"{{AdministracionEnJson}}"},{"id":"{{Direccion.Id}}","nombre":"{{DireccionEnJson}}"}]}""",
            registro.Despues);
    }

    [Theory]
    [InlineData("Nombre")]
    [InlineData("ApellidoPaterno")]
    [InlineData("ApellidoMaterno")]
    [InlineData("NumeroDeEmpleado")]
    [InlineData("Funciones")]
    public async Task Basta_un_cambio_para_guardar_y_registrar(string campo)
    {
        var comando = Funciones(beto, Ventas.Id);
        comando = campo switch
        {
            "Nombre" => comando with { Nombre = "Alberto" },
            "ApellidoPaterno" => comando with { ApellidoPaterno = "Gómez" },
            "ApellidoMaterno" => comando with { ApellidoMaterno = "Paz" },
            "NumeroDeEmpleado" => comando with { NumeroDeEmpleado = "E-9" },
            _ => comando with { Funciones = [Administracion.Id] },
        };

        Assert.True((await Editar().ManejarAsync(comando, default)).EsExito);

        Assert.Equal(1, unidad.Guardados);
        Assert.Equal("usuario.editado", Assert.Single(bitacora.Registros).Accion);
    }

    [Fact]
    public async Task Los_mismos_datos_y_funciones_en_otro_orden_no_guardan_ni_registran()
    {
        MembresiaDe(beto).CambiarFunciones([Ventas.Id, Administracion.Id]);
        MembresiaDe(beto).CambiarNumeroDeEmpleado(NumeroDeEmpleado.Crear("E-9", false).Valor);

        var resultado = await Editar().ManejarAsync(
            new EditarUsuario(beto.Id, " Ana ", "López", "", "e-9", [Administracion.Id, Ventas.Id, Ventas.Id]), default);

        Assert.Equal(["Ventas", "Administración"], resultado.Valor.Funciones.Select(f => f.Nombre));
        NadaCambio();
    }

    [Fact]
    public async Task Vaciar_el_apellido_materno_y_el_numero_los_borra()
    {
        beto.CambiarNombre(NombreDePersona.Crear("Ana", "López", "Paz").Valor);
        MembresiaDe(beto).CambiarNumeroDeEmpleado(NumeroDeEmpleado.Crear("E-9", false).Valor);

        var resultado = (await Editar().ManejarAsync(
            new EditarUsuario(beto.Id, "Ana", "López", " ", null, [Ventas.Id]), default)).Valor;

        Assert.Equal(((string?)null, (string?)null), (resultado.ApellidoMaterno, resultado.NumeroDeEmpleado));
        Assert.Null(MembresiaDe(beto).NumeroDeEmpleado);
    }

    [Fact]
    public async Task Informa_juntos_los_errores_del_nombre_del_numero_y_de_las_funciones()
    {
        var error = Assert.IsType<ErrorDeValidacion>((await Editar().ManejarAsync(
            new EditarUsuario(beto.Id, "", "López", null, "E 9", []), default)).Error);

        Assert.Equal(["nombre", "funciones", "numeroDeEmpleado"], error.Errores.Keys);
        Assert.Equal([MensajesDeUsuarios.NumeroDeEmpleadoInvalido], error.Errores["numeroDeEmpleado"]);
        Assert.Empty(membresias.Bloqueos);
        NadaCambio();
    }

    [Fact]
    public async Task Si_la_empresa_exige_el_numero_de_empleado_no_se_guarda_sin_el()
    {
        empresa.ExigirNumeroDeEmpleado(true);

        EsValidacion("numeroDeEmpleado", MensajesDeUsuarios.NumeroDeEmpleadoObligatorio,
            await Editar().ManejarAsync(Funciones(beto, Administracion.Id), default));
        Assert.Equal([Ventas.Id], MembresiaDe(beto).FuncionIds);
        NadaCambio();
    }

    [Fact]
    public async Task Un_numero_que_ya_tiene_otra_persona_de_la_empresa_responde_conflicto()
    {
        MembresiaDe(ana).CambiarNumeroDeEmpleado(NumeroDeEmpleado.Crear("E-1", false).Valor);

        var resultado = await Editar().ManejarAsync(Funciones(beto, Ventas.Id) with { NumeroDeEmpleado = "e-1" }, default);

        Assert.Equal(
            MensajesDeUsuarios.NumeroDeEmpleadoRepetido, Assert.IsType<ErrorDeConflicto>(resultado.Error).Mensaje);
        Assert.Null(MembresiaDe(beto).NumeroDeEmpleado);
        NadaCambio();
    }

    [Fact]
    public async Task La_persona_conserva_su_propio_numero_al_editar_lo_demas()
    {
        MembresiaDe(beto).CambiarNumeroDeEmpleado(NumeroDeEmpleado.Crear("E-9", false).Valor);

        var resultado = await Editar().ManejarAsync(Funciones(beto, Administracion.Id), default);

        Assert.Equal("E-9", resultado.Valor.NumeroDeEmpleado);
        Assert.Equal(1, unidad.Guardados);
    }

    [Fact]
    public async Task Editar_a_una_persona_de_otra_empresa_no_la_encuentra()
    {
        var deOtra = Persona("de-otra@empresa.mx", Guid.CreateVersion7(), Plantilla.Ventas);

        var resultado = await Editar().ManejarAsync(
            new EditarUsuario(deOtra.Id, "Otra", "Persona", null, null, [Ventas.Id]), default);

        Assert.Equal(MensajesDeUsuarios.NoExiste, Assert.IsType<ErrorNoEncontrado>(resultado.Error).Mensaje);
        NadaCambio();
    }

    [Fact]
    public async Task No_se_edita_a_una_persona_desactivada()
    {
        MembresiaDe(beto).Desactivar();

        EsRegla(MensajesDeUsuarios.Desactivada,
            await Editar().ManejarAsync(Funciones(beto, Ventas.Id) with { Nombre = "Alberto" }, default));
        Assert.Equal("Ana", beto.Nombre);
        NadaCambio();
    }

    [Fact]
    public async Task Cambiar_a_funciones_que_no_son_de_la_empresa_es_un_error_de_validacion()
    {
        EsValidacion("funciones", "Una de las funciones no existe.",
            await Editar().ManejarAsync(Funciones(beto, Guid.CreateVersion7()), default));
        Assert.Empty(membresias.Bloqueos);
        NadaCambio();
    }

    [Fact]
    public async Task La_ultima_persona_de_Direccion_no_se_quita_Direccion()
    {
        EsRegla(MensajesDeUsuarios.NoPuedesQuitarteDireccion,
            await Editar().ManejarAsync(Funciones(ana, Ventas.Id), default));
        Assert.Equal([Direccion.Id], MembresiaDe(ana).FuncionIds);
        NadaCambio();
    }

    [Fact]
    public async Task Cada_quien_puede_corregir_su_propio_nombre()
    {
        var resultado = await Editar().ManejarAsync(Funciones(ana, Direccion.Id) with { Nombre = "Ana María" }, default);

        Assert.Equal("Ana María López", resultado.Valor.NombreCompleto);
    }

    [Fact]
    public async Task Sin_Direccion_no_se_le_quita_Direccion_a_la_ultima_persona()
    {
        Quien = beto.Id;

        EsRegla(MensajesDeUsuarios.SoloDireccion, await Editar().ManejarAsync(Funciones(ana, Ventas.Id), default));
        NadaCambio();
    }

    [Fact]
    public async Task Sin_Direccion_tampoco_se_cambia_el_nombre_de_una_persona_de_Direccion()
    {
        Quien = beto.Id;

        EsRegla(MensajesDeUsuarios.SoloDireccion,
            await Editar().ManejarAsync(Funciones(ana, Direccion.Id) with { Nombre = "Otra" }, default));
        Assert.Equal("Ana", ana.Nombre);
        NadaCambio();
    }

    [Fact]
    public async Task Sin_Direccion_se_edita_a_alguien_sin_Direccion()
    {
        var carla = Persona("carla@empresa.mx", Plantilla.Ventas);
        Quien = beto.Id;

        var resultado = await Editar().ManejarAsync(Funciones(carla, Administracion.Id) with { Nombre = "Carla" }, default);

        Assert.Equal("Carla López", resultado.Valor.NombreCompleto);
    }

    [Fact]
    public async Task Un_conflicto_al_guardar_la_edicion_es_un_cambio_simultaneo()
    {
        unidad = new UnidadDeTrabajoFalsa(new ErrorDeConflicto("El registro ya existe."));

        var resultado = await Editar().ManejarAsync(Funciones(beto, Administracion.Id), default);

        Assert.Equal(MensajesDeUsuarios.CambioSimultaneo, Assert.IsType<ErrorDeConflicto>(resultado.Error).Mensaje);
    }

    [Fact]
    public async Task Otro_error_al_guardar_la_edicion_se_regresa_tal_cual()
    {
        var falla = new ErrorDeRegla("Falla inesperada.");
        unidad = new UnidadDeTrabajoFalsa(falla);

        var resultado = await Editar().ManejarAsync(Funciones(beto, Administracion.Id), default);

        Assert.Same(falla, resultado.Error);
    }

    // ---- Desactivar ----

    private DesactivarUsuarioManejador Desactivar() => new(Personas(), bitacora, unidad);

    [Fact]
    public async Task Desactiva_la_membresia_cierra_sus_sesiones_y_lo_registra()
    {
        var sello = beto.SelloDeSeguridad;
        var enOtra = membresias.Agregar(Guid.CreateVersion7(), beto.Id, Plantilla.Ventas);

        var resultado = (await Desactivar().ManejarAsync(new DesactivarUsuario(beto.Id), default)).Valor;

        Assert.False(resultado.Activo);
        Assert.False(MembresiaDe(beto).Activa);
        Assert.True(enOtra.Activa);
        Assert.True(beto.Activo);
        Assert.NotEqual(sello, beto.SelloDeSeguridad);
        Assert.Equal([Direccion.Id], membresias.Bloqueos);
        Assert.Equal(1, unidad.Guardados);
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal(("usuario.desactivado", "usuario", (Guid?)beto.Id), (registro.Accion, registro.Entidad, registro.EntidadId));
        Assert.Contains("\"activo\":true", registro.Antes);
        Assert.Contains("\"activo\":false", registro.Despues);
    }

    [Fact]
    public async Task Desactivar_a_quien_ya_esta_desactivado_no_cambia_nada()
    {
        MembresiaDe(beto).Desactivar();
        var sello = beto.SelloDeSeguridad;

        var resultado = await Desactivar().ManejarAsync(new DesactivarUsuario(beto.Id), default);

        Assert.False(resultado.Valor.Activo);
        Assert.Equal(sello, beto.SelloDeSeguridad);
        NadaCambio();
    }

    [Fact]
    public async Task Nadie_desactiva_su_propio_acceso()
    {
        EsRegla(MensajesDeUsuarios.NoPuedesDesactivarte,
            await Desactivar().ManejarAsync(new DesactivarUsuario(ana.Id), default));
        Assert.True(MembresiaDe(ana).Activa);
        NadaCambio();
    }

    [Fact]
    public async Task Sin_Direccion_no_se_desactiva_a_la_ultima_persona_de_Direccion()
    {
        Quien = beto.Id;
        var sello = ana.SelloDeSeguridad;

        EsRegla(MensajesDeUsuarios.SoloDireccion,
            await Desactivar().ManejarAsync(new DesactivarUsuario(ana.Id), default));
        Assert.True(MembresiaDe(ana).Activa);
        Assert.Equal(sello, ana.SelloDeSeguridad);
        NadaCambio();
    }

    [Fact]
    public async Task Desactivar_a_alguien_que_no_es_de_la_empresa_no_lo_encuentra()
    {
        Assert.IsType<ErrorNoEncontrado>(
            (await Desactivar().ManejarAsync(new DesactivarUsuario(Guid.CreateVersion7()), default)).Error);
        NadaCambio();
    }

    [Fact]
    public async Task Un_conflicto_al_desactivar_es_un_cambio_simultaneo()
    {
        unidad = new UnidadDeTrabajoFalsa(new ErrorDeConflicto("El registro ya existe."));

        var resultado = await Desactivar().ManejarAsync(new DesactivarUsuario(beto.Id), default);

        Assert.Equal(MensajesDeUsuarios.CambioSimultaneo, Assert.IsType<ErrorDeConflicto>(resultado.Error).Mensaje);
    }

    // ---- Restablecer contraseña ----

    private RestablecerContrasenaDeUsuarioManejador Restablecer() =>
        new(Personas(), membresias, new ContrasenasFalsas(), new GeneradorFijo(), bitacora, unidad);

    [Fact]
    public async Task Restablece_con_una_temporal_que_desbloquea_y_lo_registra_sin_la_contrasena()
    {
        var hasta = DateTimeOffset.Parse("2026-12-16T20:00:00Z");
        beto.CambiarContrasena("cifrada:propia");
        beto.BloquearHasta(hasta);
        var sello = beto.SelloDeSeguridad;

        var resultado = (await Restablecer().ManejarAsync(new RestablecerContrasenaDeUsuario(beto.Id), default)).Valor;

        Assert.Equal(new ContrasenaTemporalDto(Temporal), resultado);
        Assert.Equal($"cifrada:{Temporal}", beto.HashDeContrasena);
        Assert.True(beto.DebeCambiarContrasena);
        Assert.Null(beto.BloqueadoHasta);
        Assert.NotEqual(sello, beto.SelloDeSeguridad);
        Assert.Equal(1, unidad.Guardados);
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal(
            ("usuario.contrasena-restablecida", "usuario", (Guid?)beto.Id),
            (registro.Accion, registro.Entidad, registro.EntidadId));
        Assert.Equal("""{"temporal":false,"bloqueadaHasta":"2026-12-16T20:00:00+00:00"}""", registro.Antes);
        Assert.Equal("""{"temporal":true}""", registro.Despues);
        Assert.DoesNotContain(Temporal, registro.Despues);
    }

    [Fact]
    public async Task A_quien_pertenece_a_otra_empresa_solo_se_le_restablece_desde_la_consola()
    {
        membresias.ConOtrasEmpresas.Add(beto.Id);

        EsRegla(MensajesDeUsuarios.DeOtraEmpresa,
            await Restablecer().ManejarAsync(new RestablecerContrasenaDeUsuario(beto.Id), default));
        Assert.Null(beto.HashDeContrasena);
        NadaCambio();
    }

    [Fact]
    public async Task Nadie_restablece_su_propia_contrasena_desde_usuarios()
    {
        EsRegla(MensajesDeUsuarios.NoPuedesRestablecerTuContrasena,
            await Restablecer().ManejarAsync(new RestablecerContrasenaDeUsuario(ana.Id), default));
        NadaCambio();
    }

    [Fact]
    public async Task Sin_Direccion_no_se_restablece_la_contrasena_de_Direccion()
    {
        Quien = beto.Id;

        EsRegla(MensajesDeUsuarios.SoloDireccion,
            await Restablecer().ManejarAsync(new RestablecerContrasenaDeUsuario(ana.Id), default));
        Assert.Null(ana.HashDeContrasena);
        NadaCambio();
    }

    [Fact]
    public async Task Restablecer_a_alguien_que_no_es_de_la_empresa_no_lo_encuentra()
    {
        Assert.IsType<ErrorNoEncontrado>((await Restablecer().ManejarAsync(
            new RestablecerContrasenaDeUsuario(Guid.CreateVersion7()), default)).Error);
        NadaCambio();
    }

    // ---- Restablecer el segundo factor (RF-NUC-02; S1, PR 8) ----

    private RestablecerSegundoFactorDeUsuarioManejador RestablecerSegundoFactor() =>
        new(Personas(), membresias, bitacora, unidad);

    private static void ConSegundoFactor(Usuario usuario)
    {
        usuario.PrepararSegundoFactor("clave-cifrada");
        usuario.ActivarSegundoFactor(1000, ["c1", "c2", "c3"]);
    }

    [Fact]
    public async Task Restablece_el_segundo_factor_cierra_sus_sesiones_y_lo_registra()
    {
        ConSegundoFactor(beto);
        var sello = beto.SelloDeSeguridad;

        var resultado = (await RestablecerSegundoFactor()
            .ManejarAsync(new RestablecerSegundoFactorDeUsuario(beto.Id), default)).Valor;

        Assert.Equal((beto.Id, false, true), (resultado.Id, resultado.SegundoFactorActivo, resultado.Activo));
        Assert.Equal(["Ventas"], resultado.Funciones.Select(f => f.Nombre));
        Assert.False(beto.SegundoFactorActivo);
        Assert.Empty(beto.CodigosDeRecuperacion);
        Assert.NotEqual(sello, beto.SelloDeSeguridad);
        Assert.Equal(1, unidad.Guardados);
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal(
            ("segundo-factor.restablecido", "usuario", (Guid?)beto.Id),
            (registro.Accion, registro.Entidad, registro.EntidadId));
        Assert.Equal("""{"activo":true,"codigosDeRecuperacionRestantes":3}""", registro.Antes);
        Assert.Equal("""{"activo":false,"codigosDeRecuperacionRestantes":0}""", registro.Despues);
    }

    [Fact]
    public async Task Sin_segundo_factor_activo_no_cambia_nada()
    {
        var sello = beto.SelloDeSeguridad;

        var resultado = (await RestablecerSegundoFactor()
            .ManejarAsync(new RestablecerSegundoFactorDeUsuario(beto.Id), default)).Valor;

        Assert.Equal((beto.Id, false), (resultado.Id, resultado.SegundoFactorActivo));
        Assert.Equal(sello, beto.SelloDeSeguridad);
        NadaCambio();
    }

    [Fact]
    public async Task Nadie_restablece_su_propio_segundo_factor_desde_usuarios()
    {
        ConSegundoFactor(ana);

        EsRegla(MensajesDeUsuarios.NoPuedesRestablecerTuSegundoFactor,
            await RestablecerSegundoFactor().ManejarAsync(new RestablecerSegundoFactorDeUsuario(ana.Id), default));
        Assert.True(ana.SegundoFactorActivo);
        NadaCambio();
    }

    [Fact]
    public async Task Sin_Direccion_no_se_restablece_el_segundo_factor_de_Direccion()
    {
        ConSegundoFactor(ana);
        Quien = beto.Id;

        EsRegla(MensajesDeUsuarios.SoloDireccion,
            await RestablecerSegundoFactor().ManejarAsync(new RestablecerSegundoFactorDeUsuario(ana.Id), default));
        Assert.True(ana.SegundoFactorActivo);
        NadaCambio();
    }

    [Fact]
    public async Task No_se_restablece_el_segundo_factor_de_una_persona_desactivada()
    {
        ConSegundoFactor(beto);
        MembresiaDe(beto).Desactivar();

        EsRegla(MensajesDeUsuarios.Desactivada,
            await RestablecerSegundoFactor().ManejarAsync(new RestablecerSegundoFactorDeUsuario(beto.Id), default));
        Assert.True(beto.SegundoFactorActivo);
        NadaCambio();
    }

    [Fact]
    public async Task A_quien_pertenece_a_otra_empresa_su_segundo_factor_solo_se_restablece_desde_la_consola()
    {
        ConSegundoFactor(beto);
        membresias.ConOtrasEmpresas.Add(beto.Id);

        EsRegla(MensajesDeUsuarios.SegundoFactorDeOtraEmpresa,
            await RestablecerSegundoFactor().ManejarAsync(new RestablecerSegundoFactorDeUsuario(beto.Id), default));
        Assert.True(beto.SegundoFactorActivo);
        NadaCambio();
    }

    [Fact]
    public async Task Restablecer_el_segundo_factor_de_alguien_que_no_es_de_la_empresa_no_lo_encuentra()
    {
        Assert.Equal(MensajesDeUsuarios.NoExiste, Assert.IsType<ErrorNoEncontrado>((await RestablecerSegundoFactor()
            .ManejarAsync(new RestablecerSegundoFactorDeUsuario(Guid.CreateVersion7()), default)).Error).Mensaje);
        NadaCambio();
    }

    [Fact]
    public async Task Un_conflicto_al_restablecer_el_segundo_factor_es_un_cambio_simultaneo()
    {
        ConSegundoFactor(beto);
        unidad = new UnidadDeTrabajoFalsa(new ErrorDeConflicto("El registro cambió."));

        var resultado = await RestablecerSegundoFactor()
            .ManejarAsync(new RestablecerSegundoFactorDeUsuario(beto.Id), default);

        Assert.Equal(MensajesDeUsuarios.CambioSimultaneo, Assert.IsType<ErrorDeConflicto>(resultado.Error).Mensaje);
    }

    // ---- Contexto ----

    [Fact]
    public void Sin_sesion_es_un_error_de_programacion()
    {
        Quien = null;

        Assert.Throws<InvalidOperationException>(() => Personas().QuienId);
    }

    [Fact]
    public async Task Sin_empresa_activa_es_un_error_de_programacion()
    {
        var contexto = new ContextoFijo(null, ana.Id);
        var personas = new PersonasDeLaEmpresa(contexto, contexto, usuarios, membresias, membresias.Funciones, empresas);

        await Assert.ThrowsAsync<InvalidOperationException>(() => personas.ObtenerAsync(beto.Id, default));
    }

    [Fact]
    public async Task Sin_la_empresa_activa_en_la_base_es_un_error_de_programacion()
    {
        empresas.Guardadas.Clear();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Personas().ExigeNumeroDeEmpleadoAsync(default));
    }

    [Fact]
    public async Task Una_empresa_sin_Direccion_es_un_error_de_programacion()
    {
        var almacen = Funcion.Crear("Almacén", null).Valor;

        await Assert.ThrowsAsync<InvalidOperationException>(() => Personas().BloquearDireccionAsync([almacen], default));
    }

    /// <summary>Compara los DTO por valor, incluidas sus listas de funciones.</summary>
    private sealed class ComparadorDeDtos : IEqualityComparer<UsuarioDeEmpresaDto>
    {
        public bool Equals(UsuarioDeEmpresaDto? x, UsuarioDeEmpresaDto? y) =>
            x! with { Funciones = [] } == y! with { Funciones = [] } && x.Funciones.SequenceEqual(y.Funciones);

        public int GetHashCode(UsuarioDeEmpresaDto obj) => obj.Id.GetHashCode();
    }
}
