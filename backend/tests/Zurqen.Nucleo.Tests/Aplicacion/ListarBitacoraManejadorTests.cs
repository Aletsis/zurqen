using System.Net;
using System.Text.Json;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>RF-NUC-05: consulta de la bitácora.</summary>
public sealed class ListarBitacoraManejadorTests
{
    private readonly MembresiasEnMemoria membresias = new();
    private readonly BitacoraRepositorioFalso repositorio = new();
    private readonly Guid empresaId = Guid.CreateVersion7();
    private readonly Guid usuarioId = Guid.CreateVersion7();

    private ListarBitacoraManejador Manejador(Guid? empresa = null, Guid? usuario = null)
    {
        var contexto = new ContextoFijo(empresa ?? empresaId, usuario ?? usuarioId);
        return new ListarBitacoraManejador(contexto, contexto, membresias, membresias.Funciones, repositorio);
    }

    private static RegistroConUsuario Registro(
        Guid? usuario, string? antes = null, string? despues = null, string? nombre = null, string? correo = null)
    {
        var registro = RegistroDeBitacora.Crear(
            usuario, usuario is null ? OrigenDeRegistro.Consola : OrigenDeRegistro.Web, "sesion.iniciada", "usuario",
            usuario, antes, despues, usuario is null ? null : IPAddress.Parse("203.0.113.7")).Valor;
        return new RegistroConUsuario(registro, nombre, correo);
    }

    [Theory]
    [InlineData(Plantilla.Direccion)]
    [InlineData(Plantilla.Administracion)]
    public async Task Direccion_y_administracion_la_consultan_con_el_usuario_y_el_json(Plantilla funcion)
    {
        membresias.Agregar(empresaId, usuarioId, funcion);
        var deAna = Registro(usuarioId, """{"activo":false}""", """{"activo":true}""", "Ana López", "ana@empresa.mx");
        var deConsola = Registro(null);
        repositorio.Registros.AddRange([deAna, deConsola]);

        var pagina = (await Manejador().ManejarAsync(new ListarBitacora(), default)).Valor;

        Assert.Null(pagina.SiguienteCursor);
        var ana = pagina.Elementos[0];
        Assert.Equal(deAna.Registro.Id, ana.Id);
        Assert.Equal(deAna.Registro.CreadoEn, ana.Fecha);
        Assert.Equal(new UsuarioDeBitacoraDto(usuarioId, "Ana López", "ana@empresa.mx"), ana.Usuario);
        Assert.Equal(OrigenDeRegistro.Web, ana.Origen);
        Assert.Equal(("sesion.iniciada", "usuario", (Guid?)usuarioId), (ana.Accion, ana.Entidad, ana.EntidadId));
        Assert.False(ana.Antes!.Value.GetProperty("activo").GetBoolean());
        Assert.True(ana.Despues!.Value.GetProperty("activo").GetBoolean());
        Assert.Equal("203.0.113.7", ana.Ip);
        var consola = pagina.Elementos[1];
        Assert.Null(consola.Usuario);
        Assert.Equal(OrigenDeRegistro.Consola, consola.Origen);
        Assert.Null(consola.Antes);
        Assert.Null(consola.Despues);
        Assert.Null(consola.Ip);
    }

    [Fact]
    public async Task Pasa_los_filtros_y_la_pagina_al_repositorio()
    {
        membresias.Agregar(empresaId, usuarioId, Plantilla.Direccion);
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
        membresias.Agregar(empresaId, usuarioId, Plantilla.Direccion);

        await Manejador().ManejarAsync(new ListarBitacora(Accion: accion), default);

        Assert.Null(repositorio.Consultado!.Value.Filtro.Accion);
    }

    [Fact]
    public async Task Si_hay_mas_registros_entrega_el_cursor_del_ultimo()
    {
        membresias.Agregar(empresaId, usuarioId, Plantilla.Direccion);
        repositorio.Registros.AddRange([Registro(null), Registro(null), Registro(null)]);

        var pagina = (await Manejador().ManejarAsync(new ListarBitacora(Limite: 2), default)).Valor;

        Assert.Equal(2, pagina.Elementos.Count);
        Assert.Equal(CursorDePagina.Codificar(repositorio.Registros[1].Registro.Id), pagina.SiguienteCursor);
    }

    [Fact]
    public async Task Ventas_no_la_puede_ver()
    {
        membresias.Agregar(empresaId, usuarioId, Plantilla.Ventas);

        var error = (await Manejador().ManejarAsync(new ListarBitacora(), default)).Error;

        Assert.Equal(new ErrorDeAcceso("Tu función no permite ver la bitácora."), error);
        Assert.Null(repositorio.Consultado);
    }

    [Fact]
    public async Task Sin_sesion_o_sin_membresia_activa_no_es_valido()
    {
        membresias.Agregar(empresaId, usuarioId, Plantilla.Direccion);
        var inactiva = Guid.CreateVersion7();
        membresias.Agregar(empresaId, inactiva, Plantilla.Direccion).Desactivar();
        var esperado = new ErrorDeAutenticacion(MensajesDeSesion.SesionNoValida);

        var sinUsuario = (await new ListarBitacoraManejador(
            new ContextoFijo(empresaId, null), new ContextoFijo(empresaId, null), membresias, membresias.Funciones, repositorio)
            .ManejarAsync(new ListarBitacora(), default)).Error;
        var sinEmpresa = (await new ListarBitacoraManejador(
            new ContextoFijo(null, usuarioId), new ContextoFijo(null, usuarioId), membresias, membresias.Funciones, repositorio)
            .ManejarAsync(new ListarBitacora(), default)).Error;
        var deOtraEmpresa = (await Manejador(empresa: Guid.CreateVersion7()).ManejarAsync(new ListarBitacora(), default)).Error;
        var deInactiva = (await Manejador(usuario: inactiva).ManejarAsync(new ListarBitacora(), default)).Error;

        Assert.All(new[] { sinUsuario, sinEmpresa, deOtraEmpresa, deInactiva }, e => Assert.Equal(esperado, e));
        Assert.Null(repositorio.Consultado);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Desde_debe_ser_anterior_a_hasta(int minutosDeMas)
    {
        membresias.Agregar(empresaId, usuarioId, Plantilla.Direccion);
        var desde = DateTimeOffset.UtcNow;

        var error = Assert.IsType<ErrorDeValidacion>((await Manejador()
            .ManejarAsync(new ListarBitacora(Desde: desde.AddMinutes(minutosDeMas), Hasta: desde), default)).Error);

        Assert.Equal(["La fecha final debe ser posterior a la inicial."], error.Errores["hasta"]);
        Assert.Null(repositorio.Consultado);
    }

    [Fact]
    public async Task Un_cursor_o_limite_invalido_responde_por_campo()
    {
        membresias.Agregar(empresaId, usuarioId, Plantilla.Direccion);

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
