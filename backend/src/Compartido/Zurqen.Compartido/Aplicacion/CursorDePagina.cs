using System.Buffers.Text;

namespace Zurqen.Compartido.Aplicacion;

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
        // TryDecodeFromChars lanza FormatException con texto que no es Base64 URL: primero se valida.
        Span<byte> bytes = stackalloc byte[16];
        return Base64Url.IsValid(cursor, out var largo) && largo == 16
            && Base64Url.TryDecodeFromChars(cursor, bytes, out var escritos) && escritos == 16
            ? new Guid(bytes)
            : null;
    }
}
