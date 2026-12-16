using Zurqen.Nucleo.Dominio.Funciones;

namespace Zurqen.Nucleo.Dominio.Usuarios;

/// <summary>
/// Quién debe tener segundo factor (RF-NUC-02, S1 D6): quien tenga una función que lo exige. Dirección siempre lo
/// exige; las demás, si la empresa lo decide. Cualquier persona puede activarlo aunque no se le exija.
/// </summary>
public static class ReglaDeSegundoFactor
{
    /// <param name="funcionesDeLaPersona">Las funciones de su membresía en la empresa activa.</param>
    public static bool EsObligatorio(IEnumerable<Funcion> funcionesDeLaPersona) =>
        funcionesDeLaPersona.Any(f => f.SegundoFactorObligatorio);

    /// <summary>La persona debe activarlo antes de usar el resto de ZURQEN.</summary>
    public static bool DebeActivar(Usuario usuario, IEnumerable<Funcion> funcionesDeLaPersona) =>
        !usuario.SegundoFactorActivo && EsObligatorio(funcionesDeLaPersona);
}
