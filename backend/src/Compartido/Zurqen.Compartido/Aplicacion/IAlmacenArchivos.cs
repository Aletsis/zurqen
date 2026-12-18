namespace Zurqen.Compartido.Aplicacion;

/// <summary>
/// Archivos de la empresa activa: logotipo y, después, XML y PDF (S2, D6). Cada empresa tiene su espacio: la
/// implementación lo separa con <see cref="IEmpresaActual"/>, así que un caso de uso no puede leer ni escribir los
/// archivos de otra aunque tenga su clave (RNF-SEG-02). Sin empresa activa, todo falla.
/// </summary>
/// <remarks>
/// Las claves son partes en minúsculas, números y guiones separadas por <c>/</c>, con una extensión:
/// <c>logotipo/01a27fb5.png</c>. Guardar no participa en la transacción de la base: se guarda con una clave nueva antes
/// de confirmar el cambio y se borra si no se confirmó.
/// </remarks>
public interface IAlmacenArchivos
{
    /// <summary>Guarda el archivo completo o nada; si la clave ya existe, la reemplaza.</summary>
    Task GuardarAsync(string clave, ReadOnlyMemory<byte> contenido, CancellationToken ct);

    /// <summary>El contenido, o null si la empresa activa no tiene un archivo con esa clave.</summary>
    Task<byte[]?> LeerAsync(string clave, CancellationToken ct);

    /// <summary>
    /// Borra el archivo si existe. Si el sistema no deja, lo registra y sigue: un archivo huérfano no debe deshacer una
    /// operación que ya se confirmó.
    /// </summary>
    Task BorrarAsync(string clave, CancellationToken ct);
}
