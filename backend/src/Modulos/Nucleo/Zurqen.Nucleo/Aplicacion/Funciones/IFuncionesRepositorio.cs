using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Funciones;

/// <summary>Funciones de la empresa activa (RF-NUC-03).</summary>
public interface IFuncionesRepositorio
{
    /// <summary>Todas, en <see cref="Funcion.EnOrden"/>.</summary>
    Task<IReadOnlyList<Funcion>> ListarAsync(CancellationToken ct);

    void Agregar(Funcion funcion);
}

public static class FuncionesDeLaMembresia
{
    /// <summary>Las funciones de la empresa que tiene la membresía, en <see cref="Funcion.EnOrden"/>.</summary>
    public static async Task<IReadOnlyList<Funcion>> DeAsync(
        this IFuncionesRepositorio funciones, Membresia membresia, CancellationToken ct) =>
        (await funciones.ListarAsync(ct)).Where(f => membresia.Tiene(f.Id)).ToList();
}
