using Zurqen.Nucleo.Dominio.Funciones;

namespace Zurqen.Nucleo.Aplicacion.Funciones;

/// <summary>Funciones de la empresa activa (RF-NUC-03).</summary>
public interface IFuncionesRepositorio
{
    /// <summary>Todas, en <see cref="Funcion.EnOrden"/>.</summary>
    Task<IReadOnlyList<Funcion>> ListarAsync(CancellationToken ct);

    void Agregar(Funcion funcion);
}
