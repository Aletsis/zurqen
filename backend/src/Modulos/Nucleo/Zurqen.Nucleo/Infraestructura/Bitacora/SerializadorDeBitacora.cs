using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Nucleo.Infraestructura.Bitacora;

/// <summary>
/// JSON de <c>antes</c> y <c>despues</c>: camelCase, enums como texto, sin propiedades nulas y nunca una propiedad
/// marcada con <see cref="SecretoAttribute"/>.
/// </summary>
public static class SerializadorDeBitacora
{
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { QuitarSecretos } },
    };

    /// <summary>Null si no hay dato; si no, el JSON sin las propiedades secretas, también en objetos anidados.</summary>
    public static string? Serializar(object? dato) =>
        dato is null ? null : JsonSerializer.Serialize(dato, dato.GetType(), Opciones);

    private static void QuitarSecretos(JsonTypeInfo tipo)
    {
        if (tipo.Kind != JsonTypeInfoKind.Object)
        {
            return;
        }

        for (var i = tipo.Properties.Count - 1; i >= 0; i--)
        {
            if (EsSecreto(tipo.Properties[i].AttributeProvider))
            {
                tipo.Properties.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// <see cref="Attribute.IsDefined(MemberInfo, Type, bool)"/> y no <c>MemberInfo.IsDefined</c>: este último ignora
    /// la herencia en propiedades, y una propiedad secreta sobrescrita en un tipo derivado se colaría.
    /// </summary>
    private static bool EsSecreto(ICustomAttributeProvider? proveedor) =>
        proveedor is MemberInfo miembro && Attribute.IsDefined(miembro, typeof(SecretoAttribute), inherit: true);
}
