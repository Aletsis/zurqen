using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Usuarios;

/// <summary>
/// Contraseñas de al menos 12 caracteres, sin reglas de composición (S1, PR 3): una frase larga es más segura y
/// más fácil de recordar que una corta con símbolos. El máximo evita que un texto enorme cueste caro al cifrarlo.
/// </summary>
public static class ReglasDeContrasena
{
    public const int LongitudMinima = 12;

    public const int LongitudMaxima = 128;

    public static Resultado Validar(string? contrasena, string campo)
    {
        var longitud = contrasena?.Length ?? 0;
        if (longitud < LongitudMinima)
        {
            return ErrorDeValidacion.EnCampo(campo, $"La contraseña debe tener al menos {LongitudMinima} caracteres.");
        }

        return longitud > LongitudMaxima
            ? ErrorDeValidacion.EnCampo(campo, $"La contraseña admite hasta {LongitudMaxima} caracteres.")
            : Resultado.Exito();
    }
}
