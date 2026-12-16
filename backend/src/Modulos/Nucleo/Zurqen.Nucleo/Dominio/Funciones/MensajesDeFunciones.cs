namespace Zurqen.Nucleo.Dominio.Funciones;

/// <summary>Textos que ve la persona al definir funciones (RF-NUC-03).</summary>
public static class MensajesDeFunciones
{
    public const string NombreRequerido = "Escribe el nombre de la función.";

    public static readonly string NombreMuyLargo =
        $"El nombre de la función admite hasta {Funcion.LargoMaximoDelNombre} caracteres.";

    public const string PlantillaNoValida = "La plantilla de la función no existe.";

    public const string SegundoFactorDeDireccion = "El segundo factor siempre es obligatorio para Dirección.";

    public const string SinFunciones = "Elige al menos una función.";

    public const string FuncionNoExiste = "Una de las funciones no existe.";
}
