using System.Net;
using System.Text.Json;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>RF-NUC-05: consulta de la bitácora.</summary>
public sealed class ListarBitacoraManejadorTests
{
    private readonly BitacoraRepositorioFalso repositorio = new();
    private readonly Guid usuarioId = Guid.CreateVersion7();

    private ListarBitacoraManejador Manejador() => new(repositorio);

    private static RegistroConUsuario Registro(
        Guid? usuario, string? antes = null, string? despues = null, string? nombre = null, string? correo = null)
    {
        var registro = RegistroDeBitacora.Crear(
            usuario, usuario is null ? OrigenDeRegistro.Consola : OrigenDeRegistro.Web, "sesion.iniciada", "usuario",
            usuario, antes, despues, usuario is null ? null : IPAddress.Parse("203.0.113.7")).Valor;
        return new RegistroConUsuario(registro, nombre, correo, nombre, correo);
    }

    private RegistroConUsuario Sobre(string entidad, Guid entidadId, string? nombre, string? correo) =>
        new(
            RegistroDeBitacora.Crear(
                usuarioId, OrigenDeRegistro.Web, "segundo-factor.restablecido", entidad, entidadId, null, null, null).Valor,
            "Ana López",
            "ana@empresa.mx",
            nombre,
            correo);

    [Fact]
    public async Task Nombra_a_la_persona_afectada_solo_cuando_la_accion_es_sobre_un_usuario()
    {
        var beto = Guid.CreateVersion7();
        var serie = Guid.CreateVersion7();
        repositorio.Registros.AddRange([
            Sobre(AccionesDelNucleo.EntidadUsuario, beto, "Beto Ruiz", "beto@empresa.mx"),
            Sobre(AccionesDelNucleo.EntidadUsuario, beto, null, null),
            Sobre(AccionesDelNucleo.EntidadSerie, serie, null, null),
        ]);

        var elementos = (await Manejador().ManejarAsync(new ListarBitacora(), default)).Valor.Elementos;

        Assert.Equal(new UsuarioDeBitacoraDto(beto, "Beto Ruiz", "beto@empresa.mx"), elementos[0].PersonaAfectada);
        Assert.Equal(new UsuarioDeBitacoraDto(beto, null, null), elementos[1].PersonaAfectada);
        Assert.Null(elementos[2].PersonaAfectada);
        Assert.Equal(new UsuarioDeBitacoraDto(usuarioId, "Ana López", "ana@empresa.mx"), elementos[2].Usuario);
    }

    [Fact]
    public async Task Regresa_los_registros_con_el_usuario_y_el_json()
    {
        var deAna = Registro(usuarioId, """{"activo":false}""", """{"activo":true}""", "Ana López", "ana@empresa.mx");
        var deConsola = Registro(null);
        repositorio.Registros.AddRange([deAna, deConsola]);

        var pagina = (await Manejador().ManejarAsync(new ListarBitacora(), default)).Valor;

        Assert.Null(pagina.SiguienteCursor);
        var ana = pagina.Elementos[0];
        Assert.Equal(deAna.Registro.Id, ana.Id);
        Assert.Equal(deAna.Registro.CreadoEn, ana.Fecha);
        Assert.Equal(new UsuarioDeBitacoraDto(usuarioId, "Ana López", "ana@empresa.mx"), ana.Usuario);
        Assert.Equal(ana.Usuario, ana.PersonaAfectada);
        Assert.Equal(OrigenDeRegistro.Web, ana.Origen);
        Assert.Equal(("sesion.iniciada", "usuario", (Guid?)usuarioId), (ana.Accion, ana.Entidad, ana.EntidadId));
        Assert.False(ana.Antes!.Value.GetProperty("activo").GetBoolean());
        Assert.True(ana.Despues!.Value.GetProperty("activo").GetBoolean());
        Assert.Equal("203.0.113.7", ana.Ip);
        var consola = pagina.Elementos[1];
        Assert.Null(consola.Usuario);
        Assert.Null(consola.PersonaAfectada);
        Assert.Equal(OrigenDeRegistro.Consola, consola.Origen);
        Assert.Null(consola.Antes);
        Assert.Null(consola.Despues);
        Assert.Null(consola.Ip);
    }

    [Fact]
    public async Task Pasa_los_filtros_y_la_pagina_al_repositorio()
    {
        var persona = Guid.CreateVersion7();
        var desde = new DateTimeOffset(2027, 1, 4, 0, 0, 0, TimeSpan.FromHours(-6));
        var hasta = desde.AddDays(1);
        var cursor = CursorDePagina.Codificar(Guid.CreateVersion7());

        await Manejador().ManejarAsync(new ListarBitacora(persona, " sesion.iniciada ", desde, hasta, cursor, 20), default);

        var (filtro, pagina) = repositorio.Consultado!.Value;
        Assert.Equal(new FiltroDeBitacora(persona, "sesion.iniciada", desde, hasta), filtro);
        Assert.Equal(CursorDePagina.Decodificar(cursor), pagina.DespuesDe);
        Assert.Equal(20, pagina.Limite);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Una_accion_vacia_no_filtra(string accion)
    {

        await Manejador().ManejarAsync(new ListarBitacora(Accion: accion), default);

        Assert.Null(repositorio.Consultado!.Value.Filtro.Accion);
    }

    [Fact]
    public async Task Si_hay_mas_registros_entrega_el_cursor_del_ultimo()
    {
        repositorio.Registros.AddRange([Registro(null), Registro(null), Registro(null)]);

        var pagina = (await Manejador().ManejarAsync(new ListarBitacora(Limite: 2), default)).Valor;

        Assert.Equal(2, pagina.Elementos.Count);
        Assert.Equal(CursorDePagina.Codificar(repositorio.Registros[1].Registro.Id), pagina.SiguienteCursor);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Desde_debe_ser_anterior_a_hasta(int minutosDeMas)
    {
        var desde = DateTimeOffset.UtcNow;

        var error = Assert.IsType<ErrorDeValidacion>((await Manejador()
            .ManejarAsync(new ListarBitacora(Desde: desde.AddMinutes(minutosDeMas), Hasta: desde), default)).Error);

        Assert.Equal(["La fecha final debe ser posterior a la inicial."], error.Errores["hasta"]);
        Assert.Null(repositorio.Consultado);
    }

    [Fact]
    public async Task Un_cursor_o_limite_invalido_responde_por_campo()
    {

        var cursor = Assert.IsType<ErrorDeValidacion>(
            (await Manejador().ManejarAsync(new ListarBitacora(Cursor: "no-es-cursor"), default)).Error);
        var limite = Assert.IsType<ErrorDeValidacion>(
            (await Manejador().ManejarAsync(new ListarBitacora(Limite: 0), default)).Error);

        Assert.Equal(["cursor"], cursor.Errores.Keys);
        Assert.Equal(["limite"], limite.Errores.Keys);
        Assert.Null(repositorio.Consultado);
    }

    [Fact]
    public void El_json_vacio_se_conserva()
    {
        var dto = RegistroDeBitacoraDto.Desde(Registro(null, "{}", "[]"));

        Assert.Equal(JsonValueKind.Object, dto.Antes!.Value.ValueKind);
        Assert.Equal(JsonValueKind.Array, dto.Despues!.Value.ValueKind);
    }
}
