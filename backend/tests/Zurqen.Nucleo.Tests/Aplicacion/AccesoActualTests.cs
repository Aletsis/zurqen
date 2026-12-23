using Zurqen.Compartido.Dominio;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Permisos;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Infraestructura.Autenticacion;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>RF-NUC-03: lo que la persona de la petición puede hacer, leído una vez por petición.</summary>
public sealed class AccesoActualTests
{
    private readonly UsuariosEnMemoria usuarios = new();
    private readonly MembresiasEnMemoria membresias = new();
    private readonly AjustesEnMemoria ajustes = new();
    private readonly Guid empresaId = Guid.CreateVersion7();

    private AccesoActual Acceso(Guid? empresa, Guid? usuario)
    {
        var contexto = new ContextoFijo(empresa, usuario);
        return new AccesoActual(contexto, contexto, usuarios, membresias, membresias.Funciones, ajustes, new PermisosDisponiblesFijos());
    }

    private (Usuario Usuario, Membresia Membresia) Persona(params Plantilla[] funciones)
    {
        var usuario = Crear.Usuario();
        usuarios.Agregar(usuario);
        return (usuario, membresias.Agregar(empresaId, usuario.Id, funciones));
    }

    [Fact]
    public async Task Arma_el_acceso_con_la_matriz_de_la_empresa()
    {
        var (usuario, membresia) = Persona(Plantilla.Ventas);
        var ventas = membresias.Funciones.De(empresaId, Plantilla.Ventas);
        ajustes.Agregar(AjusteDePermiso.Crear(ventas.Id, PermisosDelNucleo.Timbrar, true));

        var acceso = (await Acceso(empresaId, usuario.Id).ObtenerAsync(default))!;

        Assert.Same(usuario, acceso.Usuario);
        Assert.Same(membresia, acceso.Membresia);
        Assert.True(acceso.Vigente);
        Assert.Equal([ventas], acceso.Funciones);
        Assert.Equal([PermisosDelNucleo.Timbrar], acceso.Permisos);
        Assert.True(acceso.Puede(PermisosDelNucleo.Timbrar));
        Assert.False(acceso.Puede(PermisosDelNucleo.VerFacturas));
        Assert.False(acceso.SegundoFactorObligatorio);
        Assert.False(acceso.DebeActivarSegundoFactor);
    }

    [Fact]
    public async Task Lee_una_sola_vez_por_peticion()
    {
        var (usuario, _) = Persona(Plantilla.Direccion);
        var acceso = Acceso(empresaId, usuario.Id);

        var primero = await acceso.ObtenerAsync(default);
        var segundo = await acceso.ObtenerAsync(default);

        Assert.Same(primero, segundo);
        Assert.Equal(1, ajustes.Lecturas);
        Assert.Equal(1, membresias.Funciones.Lecturas);
    }

    [Fact]
    public async Task Sin_membresia_tampoco_vuelve_a_leer()
    {
        var usuario = Crear.Usuario();
        usuarios.Agregar(usuario);
        var acceso = Acceso(empresaId, usuario.Id);

        Assert.Null(await acceso.ObtenerAsync(default));
        membresias.Agregar(empresaId, usuario.Id, Plantilla.Direccion);
        Assert.Null(await acceso.ObtenerAsync(default));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Sin_persona_o_sin_empresa_no_hay_acceso(bool conEmpresa, bool conUsuario)
    {
        var (usuario, _) = Persona(Plantilla.Direccion);

        Assert.Null(await Acceso(conEmpresa ? empresaId : null, conUsuario ? usuario.Id : null).ObtenerAsync(default));
        Assert.Equal(0, ajustes.Lecturas);
    }

    [Fact]
    public async Task Sin_la_persona_guardada_no_hay_acceso()
    {
        var (usuario, _) = Persona(Plantilla.Direccion);
        usuarios.Guardados.Clear();

        Assert.Null(await Acceso(empresaId, usuario.Id).ObtenerAsync(default));
    }

    [Fact]
    public async Task Una_persona_o_membresia_desactivada_no_puede_nada()
    {
        var (usuario, membresia) = Persona(Plantilla.Direccion);
        var (otra, _) = Persona(Plantilla.Direccion);
        membresia.Desactivar();
        otra.Desactivar();

        var deMembresia = (await Acceso(empresaId, usuario.Id).ObtenerAsync(default))!;
        var dePersona = (await Acceso(empresaId, otra.Id).ObtenerAsync(default))!;

        Assert.False(deMembresia.Vigente);
        Assert.False(dePersona.Vigente);
        Assert.False(deMembresia.Puede(PermisosDelNucleo.ConfigurarPermisos));
        Assert.False(dePersona.Puede(PermisosDelNucleo.ConfigurarPermisos));
    }

    [Fact]
    public async Task Las_funciones_salen_en_orden_y_un_ajuste_de_segundo_factor_aplica()
    {
        var (usuario, _) = Persona(Plantilla.Direccion, Plantilla.Ventas);
        var ventas = membresias.Funciones.De(empresaId, Plantilla.Ventas);
        var direccion = membresias.Funciones.De(empresaId, Plantilla.Direccion);
        var (deVentas, _) = Persona(Plantilla.Ventas);
        ventas.ExigirSegundoFactor(true);

        var acceso = (await Acceso(empresaId, usuario.Id).ObtenerAsync(default))!;
        var soloVentas = (await Acceso(empresaId, deVentas.Id).ObtenerAsync(default))!;

        Assert.Equal([ventas, direccion], acceso.Funciones);
        Assert.True(soloVentas.SegundoFactorObligatorio);
        Assert.True(soloVentas.DebeActivarSegundoFactor);
    }

    [Fact]
    public async Task Dirección_sin_segundo_factor_debe_activarlo()
    {
        var (usuario, _) = Persona(Plantilla.Direccion);

        var acceso = (await Acceso(empresaId, usuario.Id).ObtenerAsync(default))!;

        Assert.True(acceso.SegundoFactorObligatorio);
        Assert.True(acceso.DebeActivarSegundoFactor);
    }

    private static async Task<AuthorizationHandlerContext> Evaluar(IAccesoActual acceso, params string[] permisos)
    {
        var requisito = new RequisitoDePermiso(permisos);
        var contexto = new AuthorizationHandlerContext([requisito], new ClaimsPrincipal(), null);
        await new ManejadorDePermisos(acceso, PermisosDelNucleo.Catalogo).HandleAsync(contexto);
        return contexto;
    }

    [Fact]
    public async Task El_manejador_concede_el_permiso_que_da_la_matriz()
    {
        var (usuario, _) = Persona(Plantilla.Administracion);

        var concedido = await Evaluar(Acceso(empresaId, usuario.Id), "VerBitacora");
        var negado = await Evaluar(Acceso(empresaId, usuario.Id), "ConfigurarPermisos");

        Assert.True(concedido.HasSucceeded);
        Assert.False(negado.HasSucceeded);
        Assert.True(negado.HasFailed);
        Assert.Equal(
            "No tienes permiso para realizar esta acción.",
            Assert.Single(negado.FailureReasons).Message);
    }

    [Theory]
    [InlineData("NoExiste")]
    [InlineData("4")]
    [InlineData("verbitacora")]
    public async Task El_manejador_niega_un_permiso_que_no_existe(string permiso)
    {
        var (usuario, _) = Persona(Plantilla.Direccion);

        var contexto = await Evaluar(Acceso(empresaId, usuario.Id), permiso);

        Assert.True(contexto.HasFailed);
        Assert.Equal(0, ajustes.Lecturas);
    }

    [Fact]
    public async Task El_manejador_niega_sin_sesion()
    {
        Persona(Plantilla.Direccion);

        var contexto = await Evaluar(Acceso(empresaId, null), "VerBitacora");

        Assert.True(contexto.HasFailed);
    }

    [Theory]
    [InlineData("ConfigurarPermisos", "VerBitacora")]
    [InlineData("VerBitacora", "ConfigurarPermisos")]
    [InlineData("NoExiste", "VerBitacora")]
    public async Task Con_varios_permisos_basta_con_tener_uno(string primero, string segundo)
    {
        var (usuario, _) = Persona(Plantilla.Administracion);

        Assert.True((await Evaluar(Acceso(empresaId, usuario.Id), primero, segundo)).HasSucceeded);
    }

    [Fact]
    public async Task Con_varios_permisos_sin_ninguno_se_niega()
    {
        var (usuario, _) = Persona(Plantilla.Ventas);

        var contexto = await Evaluar(Acceso(empresaId, usuario.Id), "AdministrarUsuarios", "EditarDatosDePersonas");

        Assert.True(contexto.HasFailed);
    }

    [Fact]
    public async Task Los_demas_modulos_preguntan_por_un_permiso_de_la_persona()
    {
        var (usuario, _) = Persona(Plantilla.Administracion);
        var permisos = new PermisosDeLaSesion(Acceso(empresaId, usuario.Id));

        Assert.True(await permisos.PuedeAsync(PermisosDelNucleo.Timbrar, default));
        Assert.False(await permisos.PuedeAsync(PermisosDelNucleo.ConfigurarEmpresa, default));
        Assert.False(await new PermisosDeLaSesion(Acceso(empresaId, null)).PuedeAsync(PermisosDelNucleo.Timbrar, default));
    }
}
