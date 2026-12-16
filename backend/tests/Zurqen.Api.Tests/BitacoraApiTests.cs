using System.Net.Http.Json;
using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Infraestructura.Autenticacion;
using Zurqen.Nucleo.Infraestructura.Datos;
using static Zurqen.Api.Tests.Sesiones;

namespace Zurqen.Api.Tests;

/// <summary>
/// RF-NUC-05 de punta a punta: el inicio de sesión, el bloqueo y la activación del segundo factor quedan en la
/// bitácora de la empresa, que Dirección y Administración consultan por API (la pantalla llega en el S2).
/// </summary>
public sealed class BitacoraApiTests(FabricaConReloj fabrica) : IClassFixture<FabricaConReloj>
{
    private const string Bitacora = "/api/v1/nucleo/bitacora";
    private const string ContrasenaDeVentas = "contraseña de ventas larga";

    private async Task<List<RegistroDeBitacoraDto>> Consultar(HttpClient cliente, string filtros = "")
    {
        var respuesta = await cliente.GetAsync(Bitacora + filtros);
        Exigir(respuesta, HttpStatusCode.OK);
        return [.. (await respuesta.Content.ReadFromJsonAsync<Pagina<RegistroDeBitacoraDto>>(Json))!.Elementos];
    }

    /// <summary>Dirección que ya entró, cambió la contraseña, activó el segundo factor y volvió a entrar con él.</summary>
    private async Task<(HttpClient Cliente, PersonaDePrueba Persona)> DireccionQueVolvioAEntrar()
    {
        var (_, persona) = await ConSesion(fabrica);
        fabrica.Reloj.Avanzar(TimeSpan.FromSeconds(AutenticadorTotp.SegundosPorPaso));
        return (await EntrarConSegundoFactor(fabrica, persona), persona);
    }

    /// <summary>Persona de Ventas en la empresa, con contraseña definitiva (Ventas no exige segundo factor).</summary>
    private static async Task<string> AgregarVentas(Guid empresaId)
    {
        var usuario = Usuario.Crear($"ventas-{Guid.NewGuid():N}@prueba.mx", "Beto Ventas").Valor;
        usuario.CambiarContrasena(new ContrasenasDeIdentity(new PasswordHasher<UsuarioDeIdentidad>())
            .Cifrar(usuario, ContrasenaDeVentas));
        await using NucleoDbContext db = Contexto(empresaId);
        db.Usuarios.Add(usuario);
        var ventas = await db.Funciones.Where(f => f.Plantilla == Plantilla.Ventas).Select(f => f.Id).SingleAsync();
        db.Membresias.Add(Membresia.Crear(usuario.Id, [ventas]).Valor);
        await db.SaveChangesAsync();
        return usuario.Correo.Valor;
    }

    [Fact]
    public async Task Muestra_los_inicios_de_sesion_y_la_activacion_del_segundo_factor_del_mas_reciente_al_mas_antiguo()
    {
        var (cliente, persona) = await DireccionQueVolvioAEntrar();

        var registros = await Consultar(cliente);

        Assert.Equal(
            ["sesion.iniciada", "segundo-factor.activado", "sesion.iniciada"],
            registros.Select(r => r.Accion));
        Assert.All(registros, r =>
        {
            Assert.Equal(new UsuarioDeBitacoraDto(persona.UsuarioId, "Ana Dirección", persona.Correo), r.Usuario);
            Assert.Equal(OrigenDeRegistro.Web, r.Origen);
            Assert.Equal(("usuario", (Guid?)persona.UsuarioId), (r.Entidad, r.EntidadId));
        });
        Assert.Equal("Autenticador", registros[0].Despues!.Value.GetProperty("metodo").GetString());
        Assert.True(registros[1].Despues!.Value.GetProperty("activo").GetBoolean());
        Assert.Equal(10, registros[1].Despues!.Value.GetProperty("codigosDeRecuperacionRestantes").GetInt32());
        Assert.Equal("Contrasena", registros[2].Despues!.Value.GetProperty("metodo").GetString());
        Assert.True(registros[0].Fecha > registros[2].Fecha);
    }

    [Fact]
    public async Task La_activacion_no_guarda_la_clave_ni_los_codigos_de_recuperacion()
    {
        var (cliente, persona) = await DireccionQueVolvioAEntrar();

        var activacion = (await Consultar(cliente, "?accion=segundo-factor.activado")).Single();
        var json = activacion.Antes!.Value.GetRawText() + activacion.Despues!.Value.GetRawText();

        Assert.DoesNotContain("clave", json, StringComparison.OrdinalIgnoreCase);
        Assert.All(persona.SegundoFactor!.CodigosDeRecuperacion, c => Assert.DoesNotContain(c, json));
    }

    [Fact]
    public async Task El_quinto_intento_fallido_queda_en_la_bitacora_con_la_hora_de_desbloqueo()
    {
        var (cliente, persona) = await DireccionQueVolvioAEntrar();
        var otro = Cliente(fabrica);
        HttpResponseMessage ultimo = null!;
        for (var i = 0; i < RegistroDeAutenticacion.IntentosAntesDelBloqueo; i++)
        {
            ultimo = await IniciarSesion(otro, persona.Correo, "mala contraseña");
        }

        var bloqueo = (await Consultar(cliente, "?accion=sesion.cuenta-bloqueada")).Single();

        Assert.Equal(HttpStatusCode.Locked, ultimo.StatusCode);
        Assert.Equal(persona.UsuarioId, bloqueo.Usuario!.Id);
        Assert.Equal("Contrasena", bloqueo.Despues!.Value.GetProperty("motivo").GetString());
        Assert.Equal(
            (await ultimo.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("desbloqueoEn").GetDateTimeOffset(),
            bloqueo.Despues!.Value.GetProperty("bloqueadaHasta").GetDateTimeOffset());
    }

    [Fact]
    public async Task Filtra_por_persona_accion_y_fechas()
    {
        var (cliente, persona) = await DireccionQueVolvioAEntrar();
        var ventas = await AgregarVentas(persona.EmpresaId);
        Exigir(await IniciarSesion(Cliente(fabrica), ventas, ContrasenaDeVentas), HttpStatusCode.OK);
        var todos = await Consultar(cliente);
        var masAntiguo = todos[^1].Fecha;

        var deDireccion = await Consultar(cliente, $"?usuario={persona.UsuarioId}&accion=sesion.iniciada");
        var desdeElSegundo = await Consultar(cliente, $"?desde={Uri.EscapeDataString(todos[^2].Fecha.ToString("O"))}");
        var hastaElPrimero = await Consultar(cliente, $"?hasta={Uri.EscapeDataString(masAntiguo.AddTicks(10).ToString("O"))}");

        Assert.Equal(4, todos.Count);
        Assert.Equal("Beto Ventas", todos[0].Usuario!.Nombre);
        Assert.Equal(2, deDireccion.Count);
        Assert.All(deDireccion, r => Assert.Equal(("sesion.iniciada", persona.UsuarioId), (r.Accion, r.Usuario!.Id)));
        Assert.Equal(todos.Take(3).Select(r => r.Id), desdeElSegundo.Select(r => r.Id));
        Assert.Equal([todos[^1].Id], hastaElPrimero.Select(r => r.Id));
    }

    [Fact]
    public async Task Pagina_con_cursor()
    {
        var (cliente, _) = await DireccionQueVolvioAEntrar();

        var primera = (await cliente.GetFromJsonAsync<Pagina<RegistroDeBitacoraDto>>($"{Bitacora}?limite=2", Json))!;
        var segunda = (await cliente.GetFromJsonAsync<Pagina<RegistroDeBitacoraDto>>(
            $"{Bitacora}?limite=2&cursor={primera.SiguienteCursor}", Json))!;

        Assert.Equal(2, primera.Elementos.Count);
        Assert.NotNull(primera.SiguienteCursor);
        Assert.Equal("sesion.iniciada", Assert.Single(segunda.Elementos).Accion);
        Assert.Null(segunda.SiguienteCursor);
    }

    [Fact]
    public async Task RNF_SEG_02_cada_empresa_ve_solo_su_bitacora()
    {
        var (clienteA, a) = await DireccionQueVolvioAEntrar();
        var (clienteB, b) = await DireccionQueVolvioAEntrar();

        var deA = await Consultar(clienteA);
        var deB = await Consultar(clienteB);

        Assert.All(deA, r => Assert.Equal(a.UsuarioId, r.Usuario!.Id));
        Assert.All(deB, r => Assert.Equal(b.UsuarioId, r.Usuario!.Id));
        Assert.Empty(deA.Select(r => r.Id).Intersect(deB.Select(r => r.Id)));
    }

    [Fact]
    public async Task Ventas_no_puede_consultarla()
    {
        var (_, persona) = await DireccionQueVolvioAEntrar();
        var ventas = Cliente(fabrica);
        Exigir(await IniciarSesion(ventas, await AgregarVentas(persona.EmpresaId), ContrasenaDeVentas), HttpStatusCode.OK);

        var respuesta = await ventas.GetAsync(Bitacora);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal("Tu función no permite ver la bitácora.",
            (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>(Json))!.Detail);
    }

    [Fact]
    public async Task Sin_sesion_responde_401()
    {
        var respuesta = await Cliente(fabrica).GetAsync(Bitacora);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Fechas_al_reves_responden_400_por_campo()
    {
        var (cliente, _) = await DireccionQueVolvioAEntrar();

        var respuesta = await cliente.GetAsync($"{Bitacora}?desde=2027-01-05T00:00:00Z&hasta=2027-01-04T00:00:00Z");

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal(["La fecha final debe ser posterior a la inicial."],
            (await respuesta.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Json))!.Errors["hasta"]);
    }

    [Theory]
    [InlineData("DELETE")]
    [InlineData("PUT")]
    [InlineData("POST")]
    public async Task RNF_CUM_01_no_hay_ruta_para_cambiarla_ni_borrarla(string metodo)
    {
        var (cliente, _) = await DireccionQueVolvioAEntrar();

        var respuesta = await cliente.SendAsync(new HttpRequestMessage(new HttpMethod(metodo), Bitacora));

        Assert.Equal(HttpStatusCode.MethodNotAllowed, respuesta.StatusCode);
    }
}
