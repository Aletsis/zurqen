namespace Zurqen.Nucleo.Infraestructura.Tareas;

/// <summary>Dice si este alcance es de una tarea del Worker, para que la bitácora no la confunda con un comando de consola.</summary>
public sealed class TareaActual
{
    public bool EnCurso { get; private set; }

    public void Iniciar() => EnCurso = true;
}
