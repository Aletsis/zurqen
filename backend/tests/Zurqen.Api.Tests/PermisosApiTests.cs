using Zurqen.Compartido.Dominio;
using System.Net.Http.Json;
using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Aplicacion.Funciones;
using Zurqen.Nucleo.Aplicacion.Permisos;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Infraestructura.Autenticacion;
using static Zurqen.Api.Tests.Sesiones;

namespace Zurqen.Api.Tests;

/// <summary>
/// RF-NUC-03 de punta a punta: Dirección consulta y ajusta la matriz de su empresa, los candados no se pueden quitar y
/// cada cambio queda en la bitácora (RF-NUC-05).
/// </summary>
public sealed class PermisosApiTests(FabricaConReloj fabrica) : IClassFixture<FabricaConReloj>
{
    private const string Permisos = "/api/v1/nucleo/permisos";
    private const string Bitacora = "/api/v1/nucleo/bitacora";
    private const string Contrasena = "contraseña de prueba larga";

    private static readonly IReadOnlyList<Permiso> Todos = PermisosDelNucleo.Todos;

    private async Task<(HttpClient Cliente, PersonaDePrueba Persona)> Direccion()
    {
        var (_, persona) = await ConSesion(fabrica);
        fabrica.Reloj.Avanzar(TimeSpan.FromSeconds(AutenticadorTotp.SegundosPorPaso));
        return (await EntrarConSegundoFactor(fabrica, persona), persona);
    }

    private async Task<HttpClient> Entrar(Guid empresaId, params Plantilla[] funciones)
    {
        var correo = await AgregarPersona(empresaId, Contrasena, funciones);
        var cliente = Cliente(fabrica);
        Exigir(await IniciarSesion(cliente, correo, Contrasena), HttpStatusCode.OK);
        return cliente;
    }

    private static Task<HttpResponseMessage> Cambiar(HttpClient cliente, params PermisosDeFuncion[] funciones) =>
        cliente.PutAsJsonAsync(Permisos, new CambiarPermisos(funciones), Json);

    private static async Task<T> Leer<T>(HttpResponseMessage respuesta, HttpStatusCode esperado = HttpStatusCode.OK)
    {
        Exigir(respuesta, esperado);
        return (await respuesta.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static FuncionConPermisosDto De(MatrizDePermisosDto matriz, Plantilla plantilla) =>
        matriz.Funciones.Single(f => f.Plantilla == plantilla);

    private static IEnumerable<Permiso> Concedidos(MatrizDePermisosDto matriz, Plantilla plantilla) =>
        De(matriz, plantilla).Permisos.Where(p => p.Concedido).Select(p => p.Permiso);

    /// <summary>Lo que se le pide al PUT para la función de esa plantilla, con su id tomado de la empresa.</summary>
    private static async Task<PermisosDeFuncion> Pedir(
        HttpClient direccion, Plantilla plantilla, IReadOnlyList<Permiso> permisos, bool segundoFactor)
    {
        var matriz = await Leer<MatrizDePermisosDto>(await direccion.GetAsync(Permisos));
        return new PermisosDeFuncion(De(matriz, plantilla).Id, permisos, segundoFactor);
    }

    /// <summary>Ids de las funciones de la empresa, leídos con el rol de la app (para quien no puede leer /permisos).</summary>
    private static async Task<Guid> FuncionId(Guid empresaId, Plantilla plantilla)
    {
        await using var db = Contexto(empresaId);
        return await db.Funciones.Where(f => f.Plantilla == plantilla).Select(f => f.Id).SingleAsync();
    }

    [Fact]
    public async Task Direccion_consulta_la_matriz_predeterminada_de_su_empresa()
    {
        var (direccion, _) = await Direccion();

        var matriz = await Leer<MatrizDePermisosDto>(await direccion.GetAsync(Permisos));

        Assert.Equal(["Ventas", "Administración", "Dirección"], matriz.Funciones.Select(f => f.Nombre));
        Assert.Equal(Todos.Count, matriz.Catalogo.Count);
        Assert.Equal("Configurar la empresa", matriz.Catalogo[0].Nombre);
        Assert.Equal([PermisosDelNucleo.VerCatalogosSat], Concedidos(matriz, Plantilla.Ventas));
        Assert.Equal(Todos, Concedidos(matriz, Plantilla.Direccion));
        Assert.Equal(5, De(matriz, Plantilla.Direccion).Permisos.Count(p => p.ConCandado));
        Assert.True(De(matriz, Plantilla.Direccion).SegundoFactor.ConCandado);
        Assert.All(matriz.Funciones.SelectMany(f => f.Permisos), p => Assert.Equal(p.Predeterminado, p.Concedido));
    }

    [Fact]
    public async Task Ventas_y_Administracion_no_pueden_consultar_ni_cambiar_los_permisos()
    {
        var persona = await CrearEmpresaConDireccion(fabrica);
        var ventas = await Entrar(persona.EmpresaId, Plantilla.Ventas);
        var administracion = await Entrar(persona.EmpresaId, Plantilla.Administracion);

        var respuestas = new[]
        {
            await ventas.GetAsync(Permisos),
            await Cambiar(ventas, new PermisosDeFuncion(await FuncionId(persona.EmpresaId, Plantilla.Ventas), Todos, false)),
            await administracion.GetAsync(Permisos),
            await Cambiar(
                administracion,
                new PermisosDeFuncion(await FuncionId(persona.EmpresaId, Plantilla.Administracion), Todos, false)),
        };

        Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
        Assert.Equal(
            "No tienes permiso para realizar esta acción.",
            (await respuestas[1].Content.ReadFromJsonAsync<ProblemDetails>(Json))!.Detail);
    }

    [Fact]
    public async Task Demo_concede_administrar_series_a_Ventas_y_le_exige_segundo_factor_en_su_siguiente_clic()
    {
        var (direccion, persona) = await Direccion();
        var ventas = await Entrar(persona.EmpresaId, Plantilla.Ventas);
        Assert.Equal([PermisosDelNucleo.VerCatalogosSat], (await ventas.GetFromJsonAsync<SesionDto>(Sesion, Json))!.Permisos);

        var matriz = await Leer<MatrizDePermisosDto>(
            await Cambiar(direccion, await Pedir(direccion, Plantilla.Ventas, [PermisosDelNucleo.AdministrarSeries], true)));

        Assert.Equal([PermisosDelNucleo.AdministrarSeries], Concedidos(matriz, Plantilla.Ventas));
        Assert.Equal(new PermisoDeFuncionDto(PermisosDelNucleo.AdministrarSeries, true, false, false),
            De(matriz, Plantilla.Ventas).Permisos.Single(p => p.Permiso == PermisosDelNucleo.AdministrarSeries));
        Assert.True(De(matriz, Plantilla.Ventas).SegundoFactor.Obligatorio);
        var sesion = (await ventas.GetFromJsonAsync<SesionDto>(Sesion, Json))!;
        Assert.Equal([PermisosDelNucleo.AdministrarSeries], sesion.Permisos);
        Assert.True(sesion.SegundoFactor.DebeActivar);
        var bloqueada = await ventas.GetAsync(Bitacora);
        Assert.Equal(HttpStatusCode.Forbidden, bloqueada.StatusCode);
        Assert.Equal(MensajesDeSegundoFactor.Obligatorio,
            (await bloqueada.Content.ReadFromJsonAsync<ProblemDetails>(Json))!.Detail);
        Assert.Equivalent(matriz, await Leer<MatrizDePermisosDto>(await direccion.GetAsync(Permisos)), strict: true);
    }

    [Fact]
    public async Task Quitarle_a_Direccion_administrar_usuarios_se_rechaza_con_422_y_no_cambia_nada()
    {
        var (direccion, _) = await Direccion();

        var respuesta = await Cambiar(
            direccion,
            await Pedir(direccion, Plantilla.Ventas, [PermisosDelNucleo.AdministrarSeries], false),
            await Pedir(direccion, Plantilla.Direccion, [.. Todos.Where(p => p != PermisosDelNucleo.AdministrarUsuarios)], true));

        var problema = await Leer<ProblemDetails>(respuesta, HttpStatusCode.UnprocessableEntity);
        Assert.Contains("Dirección siempre conserva", problema.Detail);
        var matriz = await Leer<MatrizDePermisosDto>(await direccion.GetAsync(Permisos));
        Assert.Equal([PermisosDelNucleo.VerCatalogosSat], Concedidos(matriz, Plantilla.Ventas));
        var pagina = await Leer<Pagina<RegistroDeBitacoraDto>>(await direccion.GetAsync(Bitacora + "?accion=permisos.cambiados"));
        Assert.Empty(pagina.Elementos);
    }

    [Fact]
    public async Task Quitarle_el_segundo_factor_a_Direccion_se_rechaza_con_422()
    {
        var (direccion, _) = await Direccion();

        var respuesta = await Cambiar(direccion, await Pedir(direccion, Plantilla.Direccion, Todos, false));

        Assert.Equal("El segundo factor siempre es obligatorio para Dirección.",
            (await Leer<ProblemDetails>(respuesta, HttpStatusCode.UnprocessableEntity)).Detail);
    }

    [Fact]
    public async Task Cada_cambio_queda_en_la_bitacora_con_quien_antes_y_despues()
    {
        var (direccion, persona) = await Direccion();

        Exigir(await Cambiar(
                direccion,
                await Pedir(direccion, Plantilla.Administracion, [PermisosDelNucleo.VerBitacora, PermisosDelNucleo.AdministrarUsuarios], false)),
            HttpStatusCode.OK);
        Exigir(await Cambiar(
                direccion,
                await Pedir(direccion, Plantilla.Administracion, [PermisosDelNucleo.VerBitacora, PermisosDelNucleo.AdministrarUsuarios], false)),
            HttpStatusCode.OK);

        var pagina = await Leer<Pagina<RegistroDeBitacoraDto>>(await direccion.GetAsync(Bitacora + "?accion=permisos.cambiados"));
        var registro = Assert.Single(pagina.Elementos);
        Assert.Equal(persona.UsuarioId, registro.Usuario!.Id);
        Assert.Equal("permisos-de-funcion", registro.Entidad);
        Assert.Null(registro.EntidadId);
        var antes = registro.Antes!.Value[0];
        var despues = registro.Despues!.Value[0];
        Assert.Equal("Administración", antes.GetProperty("nombre").GetString());
        Assert.Equal(
            await FuncionId(persona.EmpresaId, Plantilla.Administracion),
            antes.GetProperty("id").GetGuid());
        Assert.Equal(
            ["VerBitacora", "AdministrarSeries", "VerCatalogosSat"],
            antes.GetProperty("permisos").EnumerateArray().Select(p => p.GetString()));
        Assert.Equal(
            ["AdministrarUsuarios", "VerBitacora"],
            despues.GetProperty("permisos").EnumerateArray().Select(p => p.GetString()));
    }

    [Fact]
    public async Task Los_permisos_de_una_empresa_no_cambian_los_de_otra()
    {
        var (direccion, _) = await Direccion();
        var otra = await CrearEmpresaConDireccion(fabrica);
        var ventasDeLaOtra = await Entrar(otra.EmpresaId, Plantilla.Ventas);
        var deLaOtra = await FuncionId(otra.EmpresaId, Plantilla.Ventas);

        Exigir(await Cambiar(direccion, await Pedir(direccion, Plantilla.Ventas, [PermisosDelNucleo.VerBitacora], false)), HttpStatusCode.OK);
        var ajena = await Cambiar(direccion, new PermisosDeFuncion(deLaOtra, [PermisosDelNucleo.VerBitacora], false));

        Assert.Equal(HttpStatusCode.Forbidden, (await ventasDeLaOtra.GetAsync(Bitacora)).StatusCode);
        Assert.Equal(
            [PermisosDelNucleo.VerCatalogosSat],
            (await ventasDeLaOtra.GetFromJsonAsync<SesionDto>(Sesion, Json))!.Permisos);
        // Una función de otra empresa ni siquiera se ve: es como si no existiera.
        Assert.Equal(
            ["Una de las funciones no existe en esta empresa."],
            (await Leer<ValidationProblemDetails>(ajena, HttpStatusCode.BadRequest)).Errors["funciones"]);
    }

    [Fact]
    public async Task Direccion_agrega_renombra_asigna_y_elimina_una_funcion_propia()
    {
        const string ruta = Permisos + "/funciones";
        var (direccion, persona) = await Direccion();

        var matriz = await Leer<MatrizDePermisosDto>(
            await direccion.PostAsJsonAsync(ruta, new CrearFuncion("Cobranza", Plantilla.Administracion), Json));
        var id = matriz.Funciones.Single(f => f.Nombre == "Cobranza").Id;
        Exigir(
            await direccion.PostAsJsonAsync(ruta, new CrearFuncion("cobranza", null), Json), HttpStatusCode.Conflict);

        matriz = await Leer<MatrizDePermisosDto>(
            await direccion.PutAsJsonAsync($"{ruta}/{id}", new NombreDeFuncion("Crédito y cobranza"), Json));
        Assert.Equal("Crédito y cobranza", matriz.Funciones.Single(f => f.Id == id).Nombre);
        Exigir(
            await direccion.PutAsJsonAsync($"{ruta}/{De(matriz, Plantilla.Direccion).Id}", new NombreDeFuncion("Jefes"), Json),
            HttpStatusCode.UnprocessableEntity);

        var ventas = De(matriz, Plantilla.Ventas).Id;
        await AgregarPersona(persona.EmpresaId, Contrasena, Plantilla.Ventas);
        var ocupada = await Leer<ProblemDetails>(
            await direccion.DeleteAsync($"{ruta}/{ventas}"), HttpStatusCode.UnprocessableEntity);
        Assert.Equal(MensajesDeFunciones.LaTienen(1), ocupada.Detail);

        matriz = await Leer<MatrizDePermisosDto>(await direccion.DeleteAsync($"{ruta}/{id}"));
        Assert.DoesNotContain(matriz.Funciones, f => f.Id == id);
        Exigir(await direccion.DeleteAsync($"{ruta}/{id}"), HttpStatusCode.NotFound);

        var registros = await Leer<Pagina<RegistroDeBitacoraDto>>(await direccion.GetAsync(Bitacora));
        Assert.Equal(
            ["funcion.eliminada", "funcion.renombrada", "funcion.creada"],
            registros.Elementos.Where(r => r.Entidad == "funcion").Select(r => r.Accion));
    }

    [Fact]
    public async Task RNF_SEG_02_otra_empresa_no_cambia_ni_elimina_la_funcion_y_Ventas_tampoco()
    {
        var (_, una) = await Direccion();
        var (otra, _) = await Direccion();
        var ruta = $"{Permisos}/funciones/{await FuncionId(una.EmpresaId, Plantilla.Ventas)}";
        var ventas = await Entrar(una.EmpresaId, Plantilla.Ventas);

        Exigir(await otra.PutAsJsonAsync(ruta, new NombreDeFuncion("Otra"), Json), HttpStatusCode.NotFound);
        Exigir(await otra.DeleteAsync(ruta), HttpStatusCode.NotFound);
        Exigir(await ventas.PutAsJsonAsync(ruta, new NombreDeFuncion("Otra"), Json), HttpStatusCode.Forbidden);
        Exigir(await ventas.DeleteAsync(ruta), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Una_funcion_repetida_responde_400_por_campo()
    {
        var (direccion, _) = await Direccion();

        var ventas = await Pedir(direccion, Plantilla.Ventas, [], false);
        var respuesta = await Cambiar(direccion, ventas, ventas with { Permisos = [PermisosDelNucleo.AdministrarSeries] });

        var problema = await Leer<ValidationProblemDetails>(respuesta, HttpStatusCode.BadRequest);
        Assert.Equal(["Cada función puede aparecer una sola vez."], problema.Errors["funciones"]);
    }

    [Fact]
    public async Task Un_permiso_que_no_existe_responde_400()
    {
        var (direccion, _) = await Direccion();

        var respuesta = await direccion.PutAsync(
            Permisos,
            JsonContent.Create(new
            {
                funciones = new[] { new { funcionId = Guid.CreateVersion7(), permisos = new[] { "Volar" }, segundoFactorObligatorio = false } },
            }));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Sin_sesion_responde_401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Cliente(fabrica).GetAsync(Permisos)).StatusCode);
    }
}
