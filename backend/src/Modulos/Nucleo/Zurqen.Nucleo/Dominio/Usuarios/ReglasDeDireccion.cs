using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Usuarios;

/// <summary>
/// Quién tiene Dirección en la empresa al momento de un cambio: la función de sistema (plantilla Dirección) y las
/// personas con membresía activa que la tienen. Se lee con esa función bloqueada hasta guardar, para que dos cambios
/// simultáneos no dejen a la empresa sin Dirección.
/// </summary>
public sealed record SituacionDeDireccion(Guid FuncionId, IReadOnlySet<Guid> Activas)
{
    public bool EsDireccion(Guid usuarioId) => Activas.Contains(usuarioId);
}

/// <summary>
/// Reglas de Configuración › Usuarios (RF-NUC-03; S1, PR 7) para que la empresa nunca se quede sin Dirección y nadie
/// se dé Dirección sin tenerla:
/// <list type="bullet">
/// <item>Solo alguien de Dirección da, quita o cambia a una persona de Dirección (aunque otra función tenga el permiso
/// AdministrarUsuarios).</item>
/// <item>Nadie se quita a sí mismo Dirección ni se desactiva.</item>
/// </list>
/// Juntas garantizan que siempre quede al menos una persona activa con Dirección: quien quita Dirección o desactiva a
/// alguien de Dirección debe tenerla, seguir activo y ser otra persona. Por eso no hace falta contar: basta con que
/// <see cref="SituacionDeDireccion"/> se lea con la función bloqueada, y así dos personas de Dirección que se la
/// quitan una a otra al mismo tiempo no la pierden ambas. Todas responden <see cref="ErrorDeRegla"/> (422).
/// </summary>
public static class ReglasDeDireccion
{
    public static Resultado PuedeDarDeAlta(SituacionDeDireccion direccion, Guid quienId, IEnumerable<Guid> funcionIds) =>
        funcionIds.Contains(direccion.FuncionId) && !direccion.EsDireccion(quienId)
            ? new ErrorDeRegla(MensajesDeUsuarios.SoloDireccion)
            : Resultado.Exito();

    public static Resultado PuedeCambiarFunciones(
        SituacionDeDireccion direccion, Guid quienId, Membresia persona, IEnumerable<Guid> funcionIds)
    {
        var tenia = persona.Tiene(direccion.FuncionId);
        var tendra = funcionIds.Contains(direccion.FuncionId);
        if ((tenia || tendra) && !direccion.EsDireccion(quienId))
        {
            return new ErrorDeRegla(MensajesDeUsuarios.SoloDireccion);
        }

        return tenia && !tendra && persona.UsuarioId == quienId
            ? new ErrorDeRegla(MensajesDeUsuarios.NoPuedesQuitarteDireccion)
            : Resultado.Exito();
    }

    public static Resultado PuedeDesactivar(SituacionDeDireccion direccion, Guid quienId, Membresia persona)
    {
        if (persona.UsuarioId == quienId)
        {
            return new ErrorDeRegla(MensajesDeUsuarios.NoPuedesDesactivarte);
        }

        return persona.Tiene(direccion.FuncionId) && !direccion.EsDireccion(quienId)
            ? new ErrorDeRegla(MensajesDeUsuarios.SoloDireccion)
            : Resultado.Exito();
    }

    /// <summary>
    /// Una contraseña temporal da acceso a la cuenta: a una persona de Dirección solo se la genera alguien de Dirección.
    /// </summary>
    public static Resultado PuedeRestablecerContrasena(SituacionDeDireccion direccion, Guid quienId, Membresia persona) =>
        PuedeRestablecer(direccion, quienId, persona, MensajesDeUsuarios.NoPuedesRestablecerTuContrasena);

    /// <summary>
    /// Quitar el segundo factor debilita la cuenta (RF-NUC-02; S1, PR 8): las mismas reglas que la contraseña.
    /// </summary>
    public static Resultado PuedeRestablecerSegundoFactor(SituacionDeDireccion direccion, Guid quienId, Membresia persona) =>
        PuedeRestablecer(direccion, quienId, persona, MensajesDeUsuarios.NoPuedesRestablecerTuSegundoFactor);

    private static Resultado PuedeRestablecer(
        SituacionDeDireccion direccion, Guid quienId, Membresia persona, string siEsQuienLoPide)
    {
        if (persona.UsuarioId == quienId)
        {
            return new ErrorDeRegla(siEsQuienLoPide);
        }

        if (!persona.Activa)
        {
            return new ErrorDeRegla(MensajesDeUsuarios.Desactivada);
        }

        return persona.Tiene(direccion.FuncionId) && !direccion.EsDireccion(quienId)
            ? new ErrorDeRegla(MensajesDeUsuarios.SoloDireccion)
            : Resultado.Exito();
    }
}
