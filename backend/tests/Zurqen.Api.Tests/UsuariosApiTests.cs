using System.Net.Http.Json;
using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Endpoints;
using Zurqen.Nucleo.Infraestructura.Autenticacion;
using static Zurqen.Api.Tests.Sesiones;

namespace Zurqen.Api.Tests;

/// <summary>
/// RF-NUC-03 y RF-NUC-05 de punta a punta (S1, PR 7): Dirección administra a las personas de su empresa, la empresa no
/// se queda sin Dirección y cada cambio queda en la bitácora.
/// </summary>
public sealed class UsuariosApiTests(FabricaConReloj fabrica) : IClassFixture<FabricaConReloj>
{
    private const string Usuarios = "/api/v1/nucleo/usuarios";
    private const string Bitacora = "/api/v1/nucleo/bitacora";
    private const string Series = "/api/v1/nucleo/series";
    private const string Contrasena = "contraseña de prueba larga";

    private async Task<(HttpClient Cliente, PersonaDePrueba Persona)> Direccion()
    {
        var (_, persona) = await ConSesion(fabrica);
        fabrica.Reloj.Avanzar(TimeSpan.FromSeconds(AutenticadorTotp.SegundosPorPaso));
        return (await EntrarConSegundoFactor(fabrica, persona), persona);
    }

    /// <summary>Persona con contraseña definitiva que ya entró; sus funciones no deben exigir segundo factor.</summary>
    private async Task<(HttpClient Cliente, string Correo)> Entrar(Guid empresaId, params Plantilla[] funciones)
    {
        var correo = await AgregarPersona(empresaId, Contrasena, funciones);
        var cliente = Cliente(fabrica);
        Exigir(await IniciarSesion(cliente, correo, Contrasena), HttpStatusCode.OK);
        return (cliente, correo);
    }

    private static async Task<T> Leer<T>(HttpResponseMessage respuesta, HttpStatusCode esperado = HttpStatusCode.OK)
    {
        Exigir(respuesta, esperado);
        return (await respuesta.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static async Task<string?> Problema(HttpResponseMessage respuesta, HttpStatusCode esperado) =>
        (await Leer<ProblemDetails>(respuesta, esperado)).Detail;

    private static async Task<UsuarioDeEmpresaDto> Buscar(HttpClient direccion, string correo) =>
        (await Leer<Pagina<UsuarioDeEmpresaDto>>(await direccion.GetAsync(Usuarios))).Elementos.Single(u => u.Correo == correo);

    private static async Task<Guid> FuncionId(Guid empresaId, Plantilla plantilla)
    {
        await using var db = Contexto(empresaId);
        return await db.Funciones.Where(f => f.Plantilla == plantilla).Select(f => f.Id).SingleAsync();
    }

    private static Task<HttpResponseMessage> Alta(HttpClient cliente, string correo, params Guid[] funciones) =>
        cliente.PostAsJsonAsync(Usuarios, new CrearUsuario(correo, "Carla Ruiz", funciones), Json);

    private static Task<HttpResponseMessage> CambiarFunciones(HttpClient cliente, Guid usuarioId, params Guid[] funciones) =>
        cliente.PutAsJsonAsync($"{Usuarios}/{usuarioId}/funciones", new FuncionesDeUsuario(funciones), Json);

    private static async Task<RegistroDeBitacoraDto> UltimoRegistro(HttpClient direccion, string accion) =>
        (await Leer<Pagina<RegistroDeBitacoraDto>>(await direccion.GetAsync($"{Bitacora}?accion={accion}")))
            .Elementos[0];

    [Fact]
    public async Task Ventas_no_administra_usuarios_aunque_llame_a_la_API_directamente()
    {
        var (_, persona) = await Direccion();
        var (ventas, _) = await Entrar(persona.EmpresaId, Plantilla.Ventas);
        var ventasId = await FuncionId(persona.EmpresaId, Plantilla.Ventas);

        var respuestas = new[]
        {
            await ventas.GetAsync(Usuarios),
            await ventas.GetAsync($"{Usuarios}/{persona.UsuarioId}"),
            await ventas.GetAsync($"{Usuarios}/funciones"),
            await Alta(ventas, CorreoNuevo(), ventasId),
            await CambiarFunciones(ventas, persona.UsuarioId, ventasId),
            await ventas.PostAsync($"{Usuarios}/{persona.UsuarioId}/desactivar", null),
            await ventas.PostAsync($"{Usuarios}/{persona.UsuarioId}/restablecer-contrasena", null),
            await ventas.PostAsync($"{Usuarios}/{persona.UsuarioId}/restablecer-segundo-factor", null),
        };

        foreach (var respuesta in respuestas)
        {
            Assert.Equal(RespuestasDeAutorizacion.SinPermiso, await Problema(respuesta, HttpStatusCode.Forbidden));
        }
    }

    [Fact]
    public async Task Direccion_da_de_alta_a_una_persona_que_entra_con_su_contrasena_temporal()
    {
        var (direccion, persona) = await Direccion();
        var ventasId = await FuncionId(persona.EmpresaId, Plantilla.Ventas);
        var correo = CorreoNuevo();

        var respuesta = await Alta(direccion, correo.ToUpperInvariant(), ventasId);

        var creado = await Leer<UsuarioCreadoDto>(respuesta, HttpStatusCode.Created);
        Assert.Equal($"{Usuarios}/{creado.Usuario.Id}", respuesta.Headers.Location!.OriginalString);
        Assert.Equal((correo, "Carla Ruiz", true, true), (creado.Usuario.Correo, creado.Usuario.Nombre, creado.Usuario.Activo, creado.Usuario.DebeCambiarContrasena));
        Assert.Equal([new FuncionAsignadaDto(ventasId, "Ventas")], creado.Usuario.Funciones);
        Assert.Equivalent(creado.Usuario, await Leer<UsuarioDeEmpresaDto>(await direccion.GetAsync(respuesta.Headers.Location)), strict: true);
        Assert.Equivalent(creado.Usuario, await Buscar(direccion, correo), strict: true);

        var nueva = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(nueva, correo, creado.ContrasenaTemporal));
        Assert.True((await Leer<SesionDto>(await nueva.GetAsync(Sesion))).DebeCambiarContrasena);
        Exigir(await CambiarContrasena(nueva, creado.ContrasenaTemporal, ContrasenaDefinitiva), HttpStatusCode.NoContent);

        var registro = await UltimoRegistro(direccion, AccionesDelNucleo.UsuarioCreado);
        Assert.Equal((persona.UsuarioId, creado.Usuario.Id), (registro.Usuario!.Id, registro.EntidadId!.Value));
        Assert.Null(registro.Antes);
        Assert.Equal(correo, registro.Despues!.Value.GetProperty("correo").GetString());
        Assert.DoesNotContain(creado.ContrasenaTemporal, registro.Despues.Value.GetRawText());
    }

    [Fact]
    public async Task Quien_administra_usuarios_sin_ConfigurarPermisos_lee_las_funciones_asignables()
    {
        var (direccion, persona) = await Direccion();
        var administracionId = await FuncionId(persona.EmpresaId, Plantilla.Administracion);
        Exigir(await direccion.PutAsJsonAsync("/api/v1/nucleo/permisos", new Zurqen.Nucleo.Aplicacion.Permisos.CambiarPermisos(
            [new(administracionId, [Permiso.AdministrarUsuarios], false)]), Json), HttpStatusCode.OK);
        var (administracion, _) = await Entrar(persona.EmpresaId, Plantilla.Administracion);

        var funciones = await Leer<List<FuncionAsignableDto>>(await administracion.GetAsync($"{Usuarios}/funciones"));

        Assert.Equal(HttpStatusCode.Forbidden, (await administracion.GetAsync("/api/v1/nucleo/permisos")).StatusCode);
        Assert.Equal(
            [("Ventas", false), ("Administración", false), ("Dirección", true)],
            funciones.Select(f => (f.Nombre, f.EsDireccion)));
        Assert.Equal(administracionId, funciones[1].Id);
    }

    [Fact]
    public async Task Un_correo_registrado_o_una_funcion_de_otra_empresa_no_se_aceptan()
    {
        var (direccion, persona) = await Direccion();
        var (_, otra) = await Direccion();
        var ventasId = await FuncionId(persona.EmpresaId, Plantilla.Ventas);

        Assert.Equal(MensajesDeUsuarios.CorreoRegistrado,
            await Problema(await Alta(direccion, otra.Correo, ventasId), HttpStatusCode.Conflict));
        var invalido = await Leer<HttpValidationProblemDetails>(
            await Alta(direccion, CorreoNuevo(), await FuncionId(otra.EmpresaId, Plantilla.Ventas)),
            HttpStatusCode.BadRequest);
        Assert.Equal(["Una de las funciones no existe."], invalido.Errors["funciones"]);
    }

    [Fact]
    public async Task Un_cambio_de_funciones_aplica_en_la_siguiente_peticion_sin_cerrar_sesion()
    {
        var (direccion, persona) = await Direccion();
        var (ventas, correo) = await Entrar(persona.EmpresaId, Plantilla.Ventas);
        var usuario = await Buscar(direccion, correo);
        var administracionId = await FuncionId(persona.EmpresaId, Plantilla.Administracion);
        Assert.Equal(HttpStatusCode.Forbidden, (await ventas.GetAsync(Series)).StatusCode);

        var cambiado = await Leer<UsuarioDeEmpresaDto>(await CambiarFunciones(direccion, usuario.Id, administracionId));

        Assert.Equal([new FuncionAsignadaDto(administracionId, "Administración")], cambiado.Funciones);
        Assert.Equal(HttpStatusCode.OK, (await ventas.GetAsync(Series)).StatusCode);
        var sesion = await Leer<SesionDto>(await ventas.GetAsync(Sesion));
        Assert.Contains(Permiso.AdministrarSeries, sesion.Permisos);
        var registro = await UltimoRegistro(direccion, AccionesDelNucleo.FuncionesDeUsuarioCambiadas);
        Assert.Equal("Ventas", registro.Antes!.Value.GetProperty("funciones")[0].GetProperty("nombre").GetString());
        Assert.Equal("Administración", registro.Despues!.Value.GetProperty("funciones")[0].GetProperty("nombre").GetString());
    }

    [Fact]
    public async Task La_ultima_persona_de_Direccion_no_se_quita_Direccion_ni_se_desactiva()
    {
        var (direccion, persona) = await Direccion();
        var ventasId = await FuncionId(persona.EmpresaId, Plantilla.Ventas);

        Assert.Equal(MensajesDeUsuarios.NoPuedesQuitarteDireccion, await Problema(
            await CambiarFunciones(direccion, persona.UsuarioId, ventasId), HttpStatusCode.UnprocessableEntity));
        Assert.Equal(MensajesDeUsuarios.NoPuedesDesactivarte, await Problema(
            await direccion.PostAsync($"{Usuarios}/{persona.UsuarioId}/desactivar", null),
            HttpStatusCode.UnprocessableEntity));

        var yo = await Leer<UsuarioDeEmpresaDto>(await direccion.GetAsync($"{Usuarios}/{persona.UsuarioId}"));
        Assert.True(yo.Activo);
        Assert.Equal(["Dirección"], yo.Funciones.Select(f => f.Nombre));
    }

    [Fact]
    public async Task Quien_administra_usuarios_sin_Direccion_no_toca_a_Direccion_ni_se_la_da()
    {
        var (direccion, persona) = await Direccion();
        var administracionId = await FuncionId(persona.EmpresaId, Plantilla.Administracion);
        var direccionId = await FuncionId(persona.EmpresaId, Plantilla.Direccion);
        Exigir(await direccion.PutAsJsonAsync("/api/v1/nucleo/permisos", new Zurqen.Nucleo.Aplicacion.Permisos.CambiarPermisos(
            [new(administracionId, [Permiso.AdministrarUsuarios], false)]), Json), HttpStatusCode.OK);
        var (administracion, correo) = await Entrar(persona.EmpresaId, Plantilla.Administracion);
        var yo = await Buscar(direccion, correo);

        Assert.Equal(MensajesDeUsuarios.SoloDireccion, await Problema(
            await CambiarFunciones(administracion, yo.Id, administracionId, direccionId),
            HttpStatusCode.UnprocessableEntity));
        Assert.Equal(MensajesDeUsuarios.SoloDireccion, await Problema(
            await administracion.PostAsync($"{Usuarios}/{persona.UsuarioId}/desactivar", null),
            HttpStatusCode.UnprocessableEntity));
        Assert.Equal(MensajesDeUsuarios.SoloDireccion, await Problema(
            await administracion.PostAsync($"{Usuarios}/{persona.UsuarioId}/restablecer-contrasena", null),
            HttpStatusCode.UnprocessableEntity));
        Assert.Equal(MensajesDeUsuarios.SoloDireccion, await Problema(
            await administracion.PostAsync($"{Usuarios}/{persona.UsuarioId}/restablecer-segundo-factor", null),
            HttpStatusCode.UnprocessableEntity));
        Assert.Equal(HttpStatusCode.Created, (await Alta(administracion, CorreoNuevo(), administracionId)).StatusCode);
    }

    [Fact]
    public async Task Una_persona_desactivada_pierde_la_sesion_y_ya_no_puede_entrar()
    {
        var (direccion, persona) = await Direccion();
        var (desactivada, correo) = await Entrar(persona.EmpresaId, Plantilla.Administracion);
        var usuario = await Buscar(direccion, correo);
        Assert.Equal(HttpStatusCode.OK, (await desactivada.GetAsync(Series)).StatusCode);

        var resultado = await Leer<UsuarioDeEmpresaDto>(
            await direccion.PostAsync($"{Usuarios}/{usuario.Id}/desactivar", null));

        Assert.False(resultado.Activo);
        Assert.Equal(HttpStatusCode.Forbidden, (await desactivada.GetAsync(Series)).StatusCode);
        Assert.Equal(MensajesDeSesion.SesionNoValida,
            await Problema(await desactivada.GetAsync(Sesion), HttpStatusCode.Unauthorized));
        Assert.Equal(HttpStatusCode.Unauthorized, (await desactivada.GetAsync(Series)).StatusCode);
        Assert.Equal(MensajesDeSesion.SinEmpresa,
            await Problema(await IniciarSesion(Cliente(fabrica), correo, Contrasena), HttpStatusCode.Forbidden));
        Assert.False((await Buscar(direccion, correo)).Activo);
        var registro = await UltimoRegistro(direccion, AccionesDelNucleo.UsuarioDesactivado);
        Assert.True(registro.Antes!.Value.GetProperty("activo").GetBoolean());
        Assert.False(registro.Despues!.Value.GetProperty("activo").GetBoolean());
    }

    [Fact]
    public async Task El_sello_renovado_cierra_tambien_la_sesion_al_revisarse()
    {
        var (direccion, persona) = await Direccion();
        var (desactivada, correo) = await Entrar(persona.EmpresaId, Plantilla.Ventas);
        var usuario = await Buscar(direccion, correo);

        Exigir(await direccion.PostAsync($"{Usuarios}/{usuario.Id}/desactivar", null), HttpStatusCode.OK);
        fabrica.Reloj.Avanzar(RegistroDeAutenticacion.RevisionDelSello + TimeSpan.FromSeconds(1));

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await desactivada.PutAsJsonAsync(Sesiones.Contrasena, new CambiarContrasena(Contrasena, "otra contraseña larga"), Json)).StatusCode);
    }

    [Fact]
    public async Task Restablecer_la_contrasena_da_una_temporal_y_la_anterior_deja_de_servir()
    {
        var (direccion, persona) = await Direccion();
        var (_, correo) = await Entrar(persona.EmpresaId, Plantilla.Ventas);
        var usuario = await Buscar(direccion, correo);

        var temporal = await Leer<ContrasenaTemporalDto>(
            await direccion.PostAsync($"{Usuarios}/{usuario.Id}/restablecer-contrasena", null));

        Assert.Equal(HttpStatusCode.Unauthorized, (await IniciarSesion(Cliente(fabrica), correo, Contrasena)).StatusCode);
        var nueva = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(nueva, correo, temporal.ContrasenaTemporal));
        Assert.True((await Leer<SesionDto>(await nueva.GetAsync(Sesion))).DebeCambiarContrasena);
        var registro = await UltimoRegistro(direccion, AccionesDelNucleo.ContrasenaRestablecida);
        Assert.Equal(usuario.Id, registro.EntidadId);
        Assert.True(registro.Despues!.Value.GetProperty("temporal").GetBoolean());
        Assert.DoesNotContain(temporal.ContrasenaTemporal, registro.Despues.Value.GetRawText());
    }

    [Fact]
    public async Task A_quien_tambien_es_de_otra_empresa_no_se_le_restablece_desde_aqui()
    {
        var (direccion, persona) = await Direccion();
        var (_, otra) = await Direccion();
        var (_, correo) = await Entrar(persona.EmpresaId, Plantilla.Ventas);
        var usuario = await Buscar(direccion, correo);
        await using (var db = Contexto(otra.EmpresaId))
        {
            db.Membresias.Add(Membresia.Crear(usuario.Id, [await FuncionId(otra.EmpresaId, Plantilla.Ventas)]).Valor);
            await db.SaveChangesAsync();
        }

        Assert.Equal(MensajesDeUsuarios.DeOtraEmpresa, await Problema(
            await direccion.PostAsync($"{Usuarios}/{usuario.Id}/restablecer-contrasena", null),
            HttpStatusCode.UnprocessableEntity));
    }

    // ---- Restablecer el segundo factor (RF-NUC-02; S1, PR 8) ----

    /// <summary>Otra persona de Dirección que ya entró y activó su segundo factor, como la empresa se lo exige.</summary>
    private async Task<(HttpClient Cliente, string Correo)> OtraDeDireccionConSegundoFactor(Guid empresaId)
    {
        var correo = await AgregarPersona(empresaId, Contrasena, Plantilla.Direccion);
        var cliente = Cliente(fabrica);
        await LeerInicio(await IniciarSesion(cliente, correo, Contrasena));
        await ActivarSegundoFactor(fabrica, cliente);
        return (cliente, correo);
    }

    [Fact]
    public async Task Restablecer_el_segundo_factor_cierra_sus_sesiones_y_lo_obliga_a_activarlo_de_nuevo()
    {
        var (direccion, persona) = await Direccion();
        var (anterior, correo) = await OtraDeDireccionConSegundoFactor(persona.EmpresaId);
        var usuario = await Buscar(direccion, correo);
        Assert.True(usuario.SegundoFactorActivo);

        var resultado = await Leer<UsuarioDeEmpresaDto>(
            await direccion.PostAsync($"{Usuarios}/{usuario.Id}/restablecer-segundo-factor", null));

        Assert.False(resultado.SegundoFactorActivo);
        Assert.True(resultado.Activo);
        fabrica.Reloj.Avanzar(RegistroDeAutenticacion.RevisionDelSello + TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.Unauthorized, (await anterior.GetAsync(Series)).StatusCode);

        var nueva = Cliente(fabrica);
        Assert.False((await LeerInicio(await IniciarSesion(nueva, correo, Contrasena))).RequiereSegundoFactor);
        Assert.Equal(MensajesDeSegundoFactor.Obligatorio,
            await Problema(await nueva.GetAsync(Series), HttpStatusCode.Forbidden));
        await ActivarSegundoFactor(fabrica, nueva);
        Assert.Equal(HttpStatusCode.OK, (await nueva.GetAsync(Series)).StatusCode);

        var registro = await UltimoRegistro(direccion, AccionesDelNucleo.SegundoFactorActivado);
        Assert.Equal(usuario.Id, registro.EntidadId);
        registro = (await Leer<Pagina<RegistroDeBitacoraDto>>(await direccion.GetAsync(
            $"{Bitacora}?accion={AccionesDelNucleo.SegundoFactorRestablecido}&usuario={persona.UsuarioId}"))).Elementos[0];
        Assert.Equal((usuario.Id, OrigenDeRegistro.Web), (registro.EntidadId!.Value, registro.Origen));
        Assert.Equal(persona.UsuarioId, registro.Usuario!.Id);
        Assert.Equal(new UsuarioDeBitacoraDto(usuario.Id, usuario.Nombre, correo), registro.PersonaAfectada);
        // Filtrar por la persona restablecida también lo trae, aunque lo hizo Dirección.
        var sobreElla = await Leer<Pagina<RegistroDeBitacoraDto>>(await direccion.GetAsync(
            $"{Bitacora}?accion={AccionesDelNucleo.SegundoFactorRestablecido}&usuario={usuario.Id}"));
        Assert.Equal([registro.Id], sobreElla.Elementos.Select(r => r.Id));
        Assert.True(registro.Antes!.Value.GetProperty("activo").GetBoolean());
        Assert.False(registro.Despues!.Value.GetProperty("activo").GetBoolean());
    }

    [Fact]
    public async Task Nadie_restablece_su_propio_segundo_factor_ni_el_de_quien_tambien_es_de_otra_empresa()
    {
        var (direccion, persona) = await Direccion();
        var (_, otra) = await Direccion();
        var (_, correo) = await OtraDeDireccionConSegundoFactor(persona.EmpresaId);
        var usuario = await Buscar(direccion, correo);
        await using (var db = Contexto(otra.EmpresaId))
        {
            db.Membresias.Add(Membresia.Crear(usuario.Id, [await FuncionId(otra.EmpresaId, Plantilla.Ventas)]).Valor);
            await db.SaveChangesAsync();
        }

        Assert.Equal(MensajesDeUsuarios.NoPuedesRestablecerTuSegundoFactor, await Problema(
            await direccion.PostAsync($"{Usuarios}/{persona.UsuarioId}/restablecer-segundo-factor", null),
            HttpStatusCode.UnprocessableEntity));
        Assert.Equal(MensajesDeUsuarios.SegundoFactorDeOtraEmpresa, await Problema(
            await direccion.PostAsync($"{Usuarios}/{usuario.Id}/restablecer-segundo-factor", null),
            HttpStatusCode.UnprocessableEntity));
        Assert.True((await Buscar(direccion, correo)).SegundoFactorActivo);
    }

    [Fact]
    public async Task Las_personas_de_otra_empresa_no_existen_para_esta()
    {
        var (direccion, persona) = await Direccion();
        var (otraDireccion, otra) = await Direccion();
        var ventasId = await FuncionId(persona.EmpresaId, Plantilla.Ventas);

        var lista = await Leer<Pagina<UsuarioDeEmpresaDto>>(await direccion.GetAsync(Usuarios));

        Assert.Equal([persona.UsuarioId], lista.Elementos.Select(u => u.Id));
        Assert.Equal(MensajesDeUsuarios.NoExiste,
            await Problema(await direccion.GetAsync($"{Usuarios}/{otra.UsuarioId}"), HttpStatusCode.NotFound));
        Assert.Equal(MensajesDeUsuarios.NoExiste, await Problema(
            await CambiarFunciones(direccion, otra.UsuarioId, ventasId), HttpStatusCode.NotFound));
        Assert.Equal(MensajesDeUsuarios.NoExiste, await Problema(
            await direccion.PostAsync($"{Usuarios}/{otra.UsuarioId}/desactivar", null), HttpStatusCode.NotFound));
        Assert.Equal(MensajesDeUsuarios.NoExiste, await Problema(
            await direccion.PostAsync($"{Usuarios}/{otra.UsuarioId}/restablecer-contrasena", null),
            HttpStatusCode.NotFound));
        Assert.True((await Leer<UsuarioDeEmpresaDto>(await otraDireccion.GetAsync($"{Usuarios}/{otra.UsuarioId}"))).Activo);
    }

    private static string CorreoNuevo() => $"carla-{Guid.NewGuid():N}@prueba.mx";
}
