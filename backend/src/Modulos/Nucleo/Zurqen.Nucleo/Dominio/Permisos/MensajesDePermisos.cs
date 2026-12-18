namespace Zurqen.Nucleo.Dominio.Permisos;

/// <summary>Mensajes de permisos que ve la persona (RF-NUC-03); las pruebas los verifican tal cual.</summary>
public static class MensajesDePermisos
{
    public const string CandadoDePermiso =
        "Dirección siempre conserva los permisos de configurar la empresa, sus certificados, los usuarios, los "
        + "permisos y los módulos, para que nadie quede fuera de ZURQEN.";

    public const string FuncionRepetida = "Cada función puede aparecer una sola vez.";

    public const string SinFunciones = "Indica al menos una función para cambiar sus permisos.";

    public const string FuncionNoExiste = "Una de las funciones no existe en esta empresa.";

    public const string PermisoNoExiste = "Uno de los permisos no existe.";

    public const string FaltanPermisos = "Indica los permisos de cada función, aunque la lista esté vacía.";

    public const string CambioSimultaneo =
        "Otra persona cambió los permisos al mismo tiempo. Vuelve a cargar la página e inténtalo de nuevo.";
}
