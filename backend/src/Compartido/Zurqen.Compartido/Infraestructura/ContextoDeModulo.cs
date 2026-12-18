using Microsoft.EntityFrameworkCore;

namespace Zurqen.Compartido.Infraestructura;

/// <summary>
/// Base del DbContext de cada módulo. En una petición, todos usan la misma conexión y la misma
/// <see cref="TransaccionCompartida"/> (S2, D4); se registra con <see cref="ConfiguracionDatos.AgregarContexto{T}"/>.
/// </summary>
public abstract class ContextoDeModulo : DbContext
{
    /// <param name="options">Las de <see cref="ConfiguracionDatos"/>.</param>
    /// <param name="transaccion">La de la petición; sin ella (dotnet ef, importador), el contexto tiene la suya.</param>
    protected ContextoDeModulo(DbContextOptions options, TransaccionCompartida? transaccion) : base(options)
    {
        Transaccion = transaccion ?? new TransaccionCompartida();
        Transaccion.Inscribir(this);
    }

    public TransaccionCompartida Transaccion { get; }
}
