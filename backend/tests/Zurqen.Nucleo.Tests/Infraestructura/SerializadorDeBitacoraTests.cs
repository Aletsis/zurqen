using System.Text.Json;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Infraestructura.Bitacora;

namespace Zurqen.Nucleo.Tests.Infraestructura;

/// <summary>S1, D7: <c>antes</c> y <c>despues</c> nunca llevan secretos.</summary>
public sealed class SerializadorDeBitacoraTests
{
    private enum Tipo
    {
        Csd,
    }

    private sealed record Certificado(
        string Rfc,
        Tipo Tipo,
        [property: Secreto] string Contrasena,
        [property: Secreto] byte[] Llave,
        string? Nota);

    private sealed record Cambio(string Quien, Certificado Certificado, IReadOnlyList<Certificado> Anteriores);

    private class Base
    {
        [Secreto]
        public virtual string Clave { get; init; } = "clave";

        public string Nombre { get; init; } = "base";
    }

    private sealed class Derivada : Base
    {
        public override string Clave { get; init; } = "otra clave";
    }

    [Fact]
    public void Quita_las_propiedades_marcadas_como_secretas_tambien_en_objetos_anidados_y_listas()
    {
        var certificado = new Certificado("ABC010101AB1", Tipo.Csd, "la contraseña", [1, 2, 3], null);

        var json = SerializadorDeBitacora.Serializar(new Cambio("Ana", certificado, [certificado]));

        Assert.Equal(
            """{"quien":"Ana","certificado":{"rfc":"ABC010101AB1","tipo":"Csd"},"anteriores":[{"rfc":"ABC010101AB1","tipo":"Csd"}]}""",
            json);
        Assert.DoesNotContain("contrase", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("llave", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Una_propiedad_secreta_sigue_siendolo_en_un_tipo_derivado()
    {
        var json = SerializadorDeBitacora.Serializar(new Derivada());

        Assert.Equal("""{"nombre":"base"}""", json);
    }

    [Fact]
    public void Usa_el_tipo_real_del_dato_y_no_el_declarado()
    {
        object dato = new { Activo = true, Cantidad = 3 };

        Assert.Equal("""{"activo":true,"cantidad":3}""", SerializadorDeBitacora.Serializar(dato));
    }

    [Fact]
    public void Sin_dato_no_hay_json()
    {
        Assert.Null(SerializadorDeBitacora.Serializar(null));
    }

    [Fact]
    public void El_resultado_es_json_valido()
    {
        var json = SerializadorDeBitacora.Serializar(new { Texto = "comillas \" y acentos á" })!;

        Assert.Equal("comillas \" y acentos á", JsonDocument.Parse(json).RootElement.GetProperty("texto").GetString());
    }
}
