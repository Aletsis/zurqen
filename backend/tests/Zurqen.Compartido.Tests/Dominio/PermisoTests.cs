using System.Text.Json;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Tests.Dominio;

/// <summary>RF-NUC-03 y RNF-MAN-03 (S2, D9): un permiso es su nombre, venga del enum del módulo que lo declara.</summary>
public sealed class PermisoTests
{
    private enum PermisoDePrueba
    {
        VerClientes,
        EditarClientes,
    }

    [Fact]
    public void Se_crea_con_el_nombre_del_valor_del_enum_del_modulo()
    {
        Assert.Equal(new Permiso("EditarClientes"), Permiso.De(PermisoDePrueba.EditarClientes));
        Assert.Equal("VerClientes", Permiso.De(PermisoDePrueba.VerClientes).ToString());
        Assert.NotEqual(new Permiso("verclientes"), Permiso.De(PermisoDePrueba.VerClientes));
    }

    [Fact]
    public void En_JSON_viaja_como_texto_con_su_nombre()
    {
        var json = JsonSerializer.Serialize(new[] { new Permiso("VerClientes") });

        Assert.Equal("[\"VerClientes\"]", json);
        Assert.Equal([new Permiso("VerClientes")], JsonSerializer.Deserialize<Permiso[]>(json)!);
    }

    [Theory]
    [InlineData("4")]
    [InlineData("{\"nombre\":\"VerClientes\"}")]
    [InlineData("null")]
    public void En_JSON_rechaza_lo_que_no_es_texto(string json)
    {
        var error = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Permiso>(json));

        Assert.Equal("Un permiso se escribe como texto con su nombre.", error.Message);
    }
}
