using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Tests.Aplicacion;

public sealed class PaginacionTests
{
    private sealed class Elemento : Entidad;

    [Fact]
    public void Sin_cursor_ni_limite_pide_la_primera_pagina_de_50()
    {
        var solicitud = SolicitudDePagina.Crear(null, null).Valor;

        Assert.Null(solicitud.DespuesDe);
        Assert.Equal(SolicitudDePagina.LimitePorOmision, solicitud.Limite);
        Assert.Equal(51, solicitud.CantidadALeer);
        Assert.Null(SolicitudDePagina.Crear("", null).Valor.DespuesDe);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(SolicitudDePagina.LimiteMaximo)]
    public void Acepta_los_limites_extremos(int limite)
    {
        Assert.Equal(limite, SolicitudDePagina.Crear(null, limite).Valor.Limite);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(SolicitudDePagina.LimiteMaximo + 1)]
    public void Rechaza_un_limite_fuera_de_rango(int limite)
    {
        var error = Assert.IsType<ErrorDeValidacion>(SolicitudDePagina.Crear(null, limite).Error);

        Assert.Equal(["El límite debe estar entre 1 y 200."], error.Errores["limite"]);
    }

    [Fact]
    public void El_cursor_lleva_al_elemento_siguiente()
    {
        var ultimo = Guid.CreateVersion7();

        var solicitud = SolicitudDePagina.Crear(CursorDePagina.Codificar(ultimo), 10).Valor;

        Assert.Equal(ultimo, solicitud.DespuesDe);
    }

    [Theory]
    [InlineData("no-es-cursor")]
    [InlineData("AAAAAAAAAAA")] // Base64 válido, pero de 8 bytes y no de 16.
    [InlineData("no")] // Base64 inválido: TryDecodeFromChars lanza en lugar de regresar false.
    [InlineData("AAAAAAAAAAAAAAAAAAAAAA!")]
    public void Rechaza_un_cursor_que_no_emitio_el_servidor(string cursor)
    {
        var error = Assert.IsType<ErrorDeValidacion>(SolicitudDePagina.Crear(cursor, 10).Error);

        Assert.Equal(["El cursor no es válido."], error.Errores["cursor"]);
        Assert.Null(CursorDePagina.Decodificar(cursor));
    }

    [Fact]
    public void Con_exactamente_el_limite_no_hay_otra_pagina()
    {
        var solicitud = SolicitudDePagina.Crear(null, 2).Valor;
        Elemento[] leidos = [new(), new()];

        var pagina = Pagina.Crear(leidos, solicitud, e => e.Id);

        Assert.Equal(leidos.Select(e => e.Id), pagina.Elementos);
        Assert.Null(pagina.SiguienteCursor);
    }

    [Fact]
    public void Con_un_elemento_de_mas_entrega_el_limite_y_el_cursor_del_ultimo_entregado()
    {
        var solicitud = SolicitudDePagina.Crear(null, 2).Valor;
        Elemento[] leidos = [new(), new(), new()];

        var pagina = Pagina.Crear(leidos, solicitud, e => e.Id);

        Assert.Equal(leidos.Take(2).Select(e => e.Id), pagina.Elementos);
        Assert.Equal(CursorDePagina.Codificar(leidos[1].Id), pagina.SiguienteCursor);
    }

    private sealed record Leido(Guid Id, string Nombre);

    [Fact]
    public void Tambien_pagina_lecturas_que_no_son_entidades_con_el_id_que_se_indique()
    {
        var solicitud = SolicitudDePagina.Crear(null, 1).Valor;
        Leido[] leidos = [new(Guid.CreateVersion7(), "primero"), new(Guid.CreateVersion7(), "segundo")];

        var pagina = Pagina.Crear(leidos, solicitud, l => l.Id, l => l.Nombre);

        Assert.Equal(["primero"], pagina.Elementos);
        Assert.Equal(CursorDePagina.Codificar(leidos[0].Id), pagina.SiguienteCursor);
    }
}
