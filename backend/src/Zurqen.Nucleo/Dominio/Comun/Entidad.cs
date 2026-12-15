namespace Zurqen.Nucleo.Dominio.Comun;

/// <summary>Base de toda entidad: identificador UUID v7 (ordenado por tiempo) y fecha de alta en UTC.</summary>
public abstract class Entidad
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public DateTimeOffset CreadoEn { get; private set; } = DateTimeOffset.UtcNow;
}
