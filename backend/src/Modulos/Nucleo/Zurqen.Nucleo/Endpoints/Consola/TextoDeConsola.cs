using System.Text;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Endpoints.Consola;

/// <summary>Traduce los errores de los casos de uso a texto para la consola, con los campos como argumentos.</summary>
internal static class TextoDeConsola
{
    public static string Error(Error error)
    {
        if (error is not ErrorDeValidacion validacion)
        {
            return error.Mensaje;
        }

        var texto = new StringBuilder(error.Mensaje);
        foreach (var (campo, mensajes) in validacion.Errores)
        {
            foreach (var mensaje in mensajes)
            {
                texto.AppendLine().Append($"  --{Argumento(campo)}: {mensaje}");
            }
        }

        return texto.ToString();
    }

    /// <summary><c>razonSocial</c> → <c>razon-social</c>, como se escribe en la consola.</summary>
    public static string Argumento(string campo) =>
        string.Concat(campo.Select(c => char.IsUpper(c) ? $"-{char.ToLowerInvariant(c)}" : c.ToString()));
}
