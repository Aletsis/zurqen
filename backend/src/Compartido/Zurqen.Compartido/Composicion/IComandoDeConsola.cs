using Microsoft.Extensions.Configuration;

namespace Zurqen.Compartido.Composicion;

/// <summary>
/// Comando que el Worker ejecuta desde la consola (por ejemplo <c>crear-empresa-inicial</c>). Cada módulo registra
/// los suyos en DI; el Worker solo busca el que se pidió por nombre. Como un endpoint, solo traduce argumentos a un
/// caso de uso y su resultado a texto.
/// </summary>
public interface IComandoDeConsola
{
    /// <summary>Nombre con el que se invoca, en minúsculas y con guiones.</summary>
    string Nombre { get; }

    /// <summary>Una línea que explica qué hace y qué argumentos lleva.</summary>
    string Descripcion { get; }

    /// <summary>
    /// Corre dentro de su propio alcance de DI. Los argumentos llegan como configuración
    /// (<c>--correo ana@ejemplo.mx</c> se lee con la clave <c>correo</c>). Regresa el código de salida.
    /// </summary>
    Task<int> EjecutarAsync(
        IServiceProvider servicios, IConfiguration argumentos, TextWriter salida, TextWriter errores, CancellationToken ct);
}
