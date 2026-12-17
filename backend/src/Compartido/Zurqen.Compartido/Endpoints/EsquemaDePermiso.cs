using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Endpoints;

/// <summary>
/// En el OpenAPI, <see cref="Permiso"/> es texto con los nombres que publican los manifiestos de los módulos compuestos
/// (RNF-MAN-03). Así el frontend genera sus tipos con todos los permisos de la plataforma sin que el Núcleo los conozca.
/// </summary>
public sealed class EsquemaDePermiso(ModulosCompuestos modulos) : IOpenApiSchemaTransformer
{
    public async Task TransformAsync(
        OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        var tipo = context.JsonTypeInfo.Type;
        if (tipo == typeof(Permiso))
        {
            schema.Type = JsonSchemaType.String;
            schema.Enum = modulos.Manifiestos
                .SelectMany(m => m.Permisos)
                .Select(d => (JsonNode)JsonValue.Create(d.Permiso.Nombre))
                .ToList();
        }
        else if (tipo != typeof(string) && EsListaDePermisos(tipo))
        {
            // El generador no sabe describir un tipo con convertidor propio y deja la lista sin elementos.
            schema.Items = await context.GetOrCreateSchemaAsync(typeof(Permiso), null, cancellationToken);
        }
    }

    private static bool EsListaDePermisos(Type tipo) =>
        tipo.GetInterfaces().Append(tipo).Any(i =>
            i.IsGenericType
            && i.GetGenericTypeDefinition() == typeof(IEnumerable<>)
            && i.GetGenericArguments()[0] == typeof(Permiso));
}

public static class OpenApiDeZurqen
{
    /// <summary>Los esquemas que la API describe a partir de los manifiestos de los módulos.</summary>
    public static OpenApiOptions AgregarEsquemasDeZurqen(this OpenApiOptions opciones) =>
        opciones.AddSchemaTransformer<EsquemaDePermiso>();
}
