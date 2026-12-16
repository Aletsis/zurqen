using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>Comando crear-empresa-inicial del Worker (S1, D10).</summary>
public sealed class CrearEmpresaInicialManejadorTests
{
    private readonly EmpresasEnMemoria empresas = new();
    private readonly UsuariosEnMemoria usuarios = new();
    private readonly MembresiasEnMemoria membresias = new();
    private readonly UnidadDeTrabajoFalsa unidad = new();

    private static CrearEmpresaInicial Comando(string correo = "ana@empresa.mx") =>
        new("abc010101ab1", "ABC SA DE CV", "601", "64000", correo, "Ana López");

    private CrearEmpresaInicialManejador Manejador(UnidadDeTrabajoFalsa? otra = null) =>
        new(empresas, usuarios, membresias, membresias.Funciones, empresas, new ContrasenasFalsas(), new GeneradorFijo(), otra ?? unidad);

    [Fact]
    public async Task Crea_la_empresa_y_a_su_persona_de_Direccion_con_contrasena_temporal()
    {
        var creada = (await Manejador().ManejarAsync(Comando(" Ana@Empresa.MX "), default)).Valor;

        var empresa = Assert.Single(empresas.Guardadas);
        var usuario = Assert.Single(usuarios.Guardados);
        var membresia = Assert.Single(membresias.Guardadas);
        Assert.Equal(new EmpresaInicialCreada(empresa.Id, usuario.Id, "ana@empresa.mx", "temp-oral-1234-abcd"), creada);
        Assert.Equal("ABC010101AB1", empresa.Rfc);
        Assert.Equal(empresa.Id, empresas.Activa);
        Assert.Equal("cifrada:temp-oral-1234-abcd", usuario.HashDeContrasena);
        Assert.True(usuario.DebeCambiarContrasena);
        Assert.Equal(usuario.Id, membresia.UsuarioId);
        var funciones = membresias.Funciones.Guardadas;
        Assert.Equal(["Ventas", "Administración", "Dirección"], funciones.Select(f => f.Nombre));
        Assert.Equal([funciones.Single(f => f.EsDireccion).Id], membresia.FuncionIds);
        Assert.Equal(1, unidad.Guardados);
    }

    [Fact]
    public async Task Informa_juntos_los_errores_de_la_empresa_y_de_la_persona()
    {
        var error = Assert.IsType<ErrorDeValidacion>((await Manejador().ManejarAsync(
            new CrearEmpresaInicial("X", "ABC", "601", "64000", "no-es-correo", " "), default)).Error);

        Assert.Equal(["rfc", "correo"], error.Errores.Keys);
        Assert.Empty(empresas.Guardadas);
        Assert.Null(empresas.Activa);
        Assert.Equal(0, unidad.Guardados);
    }

    [Theory]
    [InlineData("ABC", "ana@empresa.mx", "rfc")]
    [InlineData("ABC010101AB1", " ", "correo")]
    public async Task Un_solo_dato_invalido_tambien_detiene_el_alta(string rfc, string correo, string campo)
    {
        var error = Assert.IsType<ErrorDeValidacion>((await Manejador().ManejarAsync(
            new CrearEmpresaInicial(rfc, "ABC", "601", "64000", correo, "Ana"), default)).Error);

        Assert.Equal([campo], error.Errores.Keys);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task Un_correo_que_ya_existe_es_conflicto()
    {
        usuarios.Agregar(Crear.Usuario());

        var error = (await Manejador().ManejarAsync(Comando(), default)).Error;

        Assert.Equal(new ErrorDeConflicto("Ya existe una persona con el correo ana@empresa.mx."), error);
        Assert.Empty(empresas.Guardadas);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task Si_la_base_rechaza_un_duplicado_lo_explica()
    {
        var conflicto = new UnidadDeTrabajoFalsa(Resultado.Fallo(new ErrorDeConflicto("El registro ya existe.")));

        var error = (await Manejador(conflicto).ManejarAsync(Comando(), default)).Error;

        Assert.Equal(new ErrorDeConflicto(
            "Ya existe una empresa con el RFC ABC010101AB1 o una persona con el correo ana@empresa.mx."), error);
    }

    [Fact]
    public async Task Otro_error_al_guardar_se_propaga()
    {
        var falla = new UnidadDeTrabajoFalsa(Resultado.Fallo(new ErrorDeRegla("Otra cosa.")));

        var error = (await Manejador(falla).ManejarAsync(Comando(), default)).Error;

        Assert.Equal(new ErrorDeRegla("Otra cosa."), error);
    }
}

/// <summary>Comando restablecer-contrasena del Worker.</summary>
public sealed class RestablecerContrasenaManejadorTests
{
    private readonly UsuariosEnMemoria usuarios = new();
    private readonly UnidadDeTrabajoFalsa unidad = new();

    private RestablecerContrasenaManejador Manejador(UnidadDeTrabajoFalsa? otra = null) =>
        new(usuarios, new ContrasenasFalsas(), new GeneradorFijo("nueva-temp-0000-zzzz"), otra ?? unidad);

    [Fact]
    public async Task Asigna_una_contrasena_temporal_y_desbloquea()
    {
        var usuario = Crear.Usuario(contrasena: "la que olvidó");
        usuario.BloquearHasta(DateTimeOffset.UtcNow.AddMinutes(10));
        usuarios.Agregar(usuario);

        var restablecida = (await Manejador().ManejarAsync(new RestablecerContrasena("ANA@empresa.mx"), default)).Valor;

        Assert.Equal(new ContrasenaRestablecida("ana@empresa.mx", "nueva-temp-0000-zzzz"), restablecida);
        Assert.Equal("cifrada:nueva-temp-0000-zzzz", usuario.HashDeContrasena);
        Assert.True(usuario.DebeCambiarContrasena);
        Assert.Null(usuario.BloqueadoHasta);
        Assert.Equal(usuario.Id, usuarios.UsuarioActivado);
        Assert.Equal(1, unidad.Guardados);
    }

    [Fact]
    public async Task Un_correo_invalido_se_rechaza()
    {
        var error = Assert.IsType<ErrorDeValidacion>(
            (await Manejador().ManejarAsync(new RestablecerContrasena("ana"), default)).Error);

        Assert.Contains("correo", error.Errores.Keys);
    }

    [Fact]
    public async Task Un_correo_que_no_existe_es_no_encontrado()
    {
        var error = (await Manejador().ManejarAsync(new RestablecerContrasena("nadie@empresa.mx"), default)).Error;

        Assert.Equal(new ErrorNoEncontrado("No existe una persona con el correo nadie@empresa.mx."), error);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task Si_no_se_pudo_guardar_lo_informa()
    {
        usuarios.Agregar(Crear.Usuario());
        var falla = new UnidadDeTrabajoFalsa(Resultado.Fallo(new ErrorDeConflicto("Otro cambio.")));

        var error = (await Manejador(falla).ManejarAsync(new RestablecerContrasena("ana@empresa.mx"), default)).Error;

        Assert.Equal(new ErrorDeConflicto("Otro cambio."), error);
    }
}
