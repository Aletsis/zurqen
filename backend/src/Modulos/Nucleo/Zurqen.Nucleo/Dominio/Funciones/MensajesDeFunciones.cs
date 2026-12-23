namespace Zurqen.Nucleo.Dominio.Funciones;

/// <summary>Textos que ve la persona al definir funciones (RF-NUC-03).</summary>
public static class MensajesDeFunciones
{
    public const string NombreRequerido = "Escribe el nombre de la función.";

    public static string NombreMuyLargo =>
        $"El nombre de la función admite hasta {Funcion.LargoMaximoDelNombre} caracteres.";

    public const string PlantillaNoValida = "La plantilla de la función no existe.";

    public const string SegundoFactorDeDireccion = "El segundo factor siempre es obligatorio para Dirección.";

    public const string SinFunciones = "Elige al menos una función.";

    public const string FuncionNoExiste = "Una de las funciones no existe.";

    public const string NoExiste = "La función no existe.";

    public const string DireccionEsUnica =
        "Solo hay una función con la plantilla Dirección. Elige otra plantilla o empieza sin permisos.";

    public const string DireccionNoSeRenombra = "La función Dirección no se puede renombrar.";

    public const string DireccionNoSeElimina = "La función Dirección no se puede eliminar.";

    public static string Duplicada(string nombre) => $"Ya hay una función que se llama {nombre}.";

    public static string LaTienen(int personas) =>
        (personas == 1 ? "Una persona tiene esta función" : $"{personas} personas tienen esta función")
        + ", contando a las desactivadas. Cámbiales la función en Usuarios antes de eliminarla.";
}
