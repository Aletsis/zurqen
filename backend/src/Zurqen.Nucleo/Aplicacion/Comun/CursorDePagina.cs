using System.Buffers.Text;

namespace Zurqen.Nucleo.Aplicacion.Comun;

/// <summary>
/// Cursor opaco para el cliente: el id del último elemento en Base64 URL.
/// Opaco para que el cliente no dependa de cómo se pagina.
/// </summary>
public static class CursorDePagina
{
    public static string Codificar(Guid ultimoId) => Base64Url.EncodeToString(ultimoId.ToByteArray());

    /// <summary>Null si el texto no es un cursor emitido por <see cref="Codificar"/>.</summary>
    public static Guid? Decodificar(string cursor)
    {
        Span<byte> bytes = stackalloc byte[16];
        return Base64Url.TryDecodeFromChars(cursor, bytes, out var escritos) && escritos == 16
            ? new Guid(bytes)
            : null;
    }
}
