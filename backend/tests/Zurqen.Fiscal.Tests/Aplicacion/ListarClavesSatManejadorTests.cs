using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Aplicacion.Catalogos;
using Zurqen.Fiscal.Dominio.Catalogos;
using Zurqen.Fiscal.Tests.Soporte;
using static Zurqen.Fiscal.Tests.Soporte.BaseDePruebas;

namespace Zurqen.Fiscal.Tests.Aplicacion;

/// <summary>RF-FIS-01: consulta de un catálogo.</summary>
public sealed class ListarClavesSatManejadorTests
{
    // 03:00 UTC del 1 de enero es todavía 31 de diciembre en el centro de México (UTC-6).
    private static readonly RelojFijo Reloj = new(new DateTimeOffset(2027, 1, 1, 3, 0, 0, TimeSpan.Zero));

    private static ClaveDeCatalogo Clave(string clave) =>
        ClaveDeCatalogo.Crear(CatalogoSat.FormaPago, Leida(clave, $"Forma {clave}"), DateTimeOffset.UnixEpoch);

    [Fact]
    public async Task Sin_fecha_pide_las_vigentes_hoy_en_el_centro_de_Mexico_con_las_palabras_normalizadas()
    {
        var consulta = new ConsultaEnMemoria(Clave("01"), Clave("02"));

        var pagina = await new ListarClavesSatManejador(consulta, Reloj).ManejarAsync(
            new ListarClavesSat(CatalogoSat.FormaPago, " Crédito  débito ", null, false, null, null), default);

        Assert.Equal(["01", "02"], pagina.Valor.Elementos.Select(c => c.Clave));
        Assert.Null(pagina.Valor.SiguienteCursor);
        var pedido = consulta.Pedido!.Value;
        Assert.Equal(CatalogoSat.FormaPago, pedido.Catalogo);
        Assert.Equal(["credito", "debito"], pedido.Palabras);
        Assert.Equal(new DateOnly(2026, 12, 31), pedido.VigentesAl);
        Assert.Equal(SolicitudDePagina.LimitePorOmision, pedido.Pagina.Limite);
    }

    [Fact]
    public async Task Con_fecha_o_todas_las_pide_asi_y_pagina()
    {
        var consulta = new ConsultaEnMemoria(Clave("01"), Clave("02"), Clave("03"));
        var manejador = new ListarClavesSatManejador(consulta, Reloj);

        var conFecha = await manejador.ManejarAsync(
            new ListarClavesSat(CatalogoSat.FormaPago, null, new DateOnly(2023, 5, 1), false, null, 2), default);
        Assert.Equal(new DateOnly(2023, 5, 1), consulta.Pedido!.Value.VigentesAl);
        Assert.Equal(["01", "02"], conFecha.Valor.Elementos.Select(c => c.Clave));
        Assert.NotNull(conFecha.Valor.SiguienteCursor);

        await manejador.ManejarAsync(new ListarClavesSat(CatalogoSat.FormaPago, null, null, true, null, null), default);
        Assert.Null(consulta.Pedido!.Value.VigentesAl);
        Assert.Empty(consulta.Pedido!.Value.Palabras);
    }

    [Fact]
    public async Task Rechaza_busqueda_larga_fecha_con_todas_y_cursor_invalido_a_la_vez()
    {
        var consulta = new ConsultaEnMemoria();

        var resultado = await new ListarClavesSatManejador(consulta, Reloj).ManejarAsync(
            new ListarClavesSat(CatalogoSat.FormaPago, new string('a', 101), new DateOnly(2026, 1, 1), true, "no", null),
            default);

        var error = Assert.IsType<ErrorDeValidacion>(resultado.Error);
        Assert.Equal(["La búsqueda no puede pasar de 100 caracteres."], error.Errores["buscar"]);
        Assert.Equal(["Pide las vigentes en una fecha o todas, no las dos cosas."], error.Errores["vigentesAl"]);
        Assert.Equal(["El cursor no es válido."], error.Errores["cursor"]);
        Assert.Null(consulta.Pedido);
    }

    [Fact]
    public async Task Cien_caracteres_si_se_aceptan()
    {
        var resultado = await new ListarClavesSatManejador(new ConsultaEnMemoria(), Reloj).ManejarAsync(
            new ListarClavesSat(CatalogoSat.FormaPago, new string('a', 100), null, false, null, null), default);

        Assert.True(resultado.EsExito);
    }

    [Fact]
    public void Hoy_en_Mexico_es_la_fecha_del_centro()
    {
        Assert.Equal(new DateOnly(2026, 12, 31), FechaDeMexico.Hoy(Reloj));
        Assert.Equal(new DateOnly(2027, 1, 1),
            FechaDeMexico.Hoy(new RelojFijo(new DateTimeOffset(2027, 1, 1, 6, 0, 0, TimeSpan.Zero))));
    }
}
