using Microsoft.AspNetCore.Http;

namespace Zurqen.Compartido.Endpoints;

public static class ArchivosDeFormulario
{
    /// <summary>El contenido del archivo; vacío si no se mandó, para que el caso de uso diga cuál falta.</summary>
    public static async Task<byte[]> LeerAsync(this IFormFile? archivo, CancellationToken ct)
    {
        if (archivo is null)
        {
            return [];
        }

        using var memoria = new MemoryStream();
        await archivo.CopyToAsync(memoria, ct);
        return memoria.ToArray();
    }
}
