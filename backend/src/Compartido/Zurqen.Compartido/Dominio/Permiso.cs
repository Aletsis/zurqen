using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zurqen.Compartido.Dominio;

/// <summary>
/// Una acción que se autoriza por función (RF-NUC-03), identificada por su nombre (por ejemplo <c>VerBitacora</c>).
/// Cada módulo declara los suyos con un enum propio en su proyecto <c>Contratos</c> y los publica en su manifiesto
/// (RNF-MAN-03; S2, D9). Los nombres son únicos en toda la plataforma y no se renombran: así se guardan en la base y así
/// viajan en JSON, como texto.
/// </summary>
[JsonConverter(typeof(ConvertidorDePermiso))]
public readonly record struct Permiso(string Nombre)
{
    /// <summary>El permiso con el nombre del valor del enum de un módulo.</summary>
    public static Permiso De<TPermiso>(TPermiso permiso)
        where TPermiso : struct, Enum => new(permiso.ToString());

    public override string ToString() => Nombre;
}

/// <summary>En JSON, un permiso es su nombre: <c>"VerBitacora"</c>.</summary>
public sealed class ConvertidorDePermiso : JsonConverter<Permiso>
{
    public override Permiso Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String
            ? new Permiso(reader.GetString()!)
            : throw new JsonException("Un permiso se escribe como texto con su nombre.");

    public override void Write(Utf8JsonWriter writer, Permiso value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.Nombre);
}
