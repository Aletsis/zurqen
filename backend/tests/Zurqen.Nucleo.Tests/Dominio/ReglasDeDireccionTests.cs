using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>RF-NUC-03 (S1, PR 7): la empresa nunca se queda sin Dirección y nadie se da Dirección sin tenerla.</summary>
public sealed class ReglasDeDireccionTests
{
    private static readonly Guid Direccion = Guid.CreateVersion7();
    private static readonly Guid Ventas = Guid.CreateVersion7();
    private static readonly Guid Administracion = Guid.CreateVersion7();

    private readonly Guid quien = Guid.CreateVersion7();
    private readonly Guid otra = Guid.CreateVersion7();

    private static SituacionDeDireccion Situacion(params Guid[] activas) => new(Direccion, activas.ToHashSet());

    private static Membresia De(Guid usuarioId, params Guid[] funciones) => Membresia.Crear(usuarioId, funciones).Valor;

    private static void EsRegla(string mensaje, Resultado resultado) =>
        Assert.Equal(mensaje, Assert.IsType<ErrorDeRegla>(resultado.Error).Mensaje);

    [Fact]
    public void La_situacion_sabe_quien_es_de_Direccion()
    {
        var situacion = Situacion(quien);

        Assert.True(situacion.EsDireccion(quien));
        Assert.False(situacion.EsDireccion(otra));
    }

    [Fact]
    public void Alta_con_Direccion_solo_la_hace_alguien_de_Direccion()
    {
        Assert.True(ReglasDeDireccion.PuedeDarDeAlta(Situacion(quien), quien, [Ventas, Direccion]).EsExito);
        Assert.True(ReglasDeDireccion.PuedeDarDeAlta(Situacion(otra), quien, [Ventas]).EsExito);
        EsRegla(MensajesDeUsuarios.SoloDireccion,
            ReglasDeDireccion.PuedeDarDeAlta(Situacion(otra), quien, [Direccion]));
    }

    [Fact]
    public void Cambiar_funciones_sin_tocar_Direccion_lo_hace_cualquiera_con_el_permiso()
    {
        Assert.True(ReglasDeDireccion.PuedeCambiarFunciones(
            Situacion(otra), quien, De(Guid.CreateVersion7(), Ventas), [Administracion]).EsExito);
    }

    [Fact]
    public void Darse_Direccion_sin_tenerla_se_rechaza()
    {
        EsRegla(MensajesDeUsuarios.SoloDireccion, ReglasDeDireccion.PuedeCambiarFunciones(
            Situacion(otra), quien, De(quien, Administracion), [Administracion, Direccion]));
    }

    [Fact]
    public void Dar_Direccion_a_otra_persona_lo_hace_Direccion()
    {
        Assert.True(ReglasDeDireccion.PuedeCambiarFunciones(
            Situacion(quien), quien, De(otra, Ventas), [Ventas, Direccion]).EsExito);
    }

    [Fact]
    public void Cambiar_las_demas_funciones_de_alguien_de_Direccion_exige_Direccion()
    {
        var persona = De(otra, Direccion, Ventas);

        EsRegla(MensajesDeUsuarios.SoloDireccion, ReglasDeDireccion.PuedeCambiarFunciones(
            Situacion(otra), quien, persona, [Direccion]));
        Assert.True(ReglasDeDireccion.PuedeCambiarFunciones(
            Situacion(quien, otra), quien, persona, [Direccion]).EsExito);
    }

    [Fact]
    public void Nadie_se_quita_a_si_mismo_Direccion_aunque_haya_otras_personas_de_Direccion()
    {
        EsRegla(MensajesDeUsuarios.NoPuedesQuitarteDireccion, ReglasDeDireccion.PuedeCambiarFunciones(
            Situacion(quien, otra), quien, De(quien, Direccion, Ventas), [Ventas]));
    }

    [Fact]
    public void Cambiar_sus_otras_funciones_conservando_Direccion_se_permite()
    {
        Assert.True(ReglasDeDireccion.PuedeCambiarFunciones(
            Situacion(quien), quien, De(quien, Direccion), [Direccion, Ventas]).EsExito);
    }

    [Fact]
    public void Direccion_le_quita_Direccion_a_otra_persona()
    {
        Assert.True(ReglasDeDireccion.PuedeCambiarFunciones(
            Situacion(quien, otra), quien, De(otra, Direccion), [Ventas]).EsExito);
    }

    [Fact]
    public void Quien_perdio_Direccion_mientras_tanto_ya_no_puede_quitarsela_a_la_ultima()
    {
        // Las dos personas de Dirección se la quitan una a otra al mismo tiempo: la segunda lee, con la función
        // bloqueada, que ya no la tiene, y la primera conserva la suya.
        EsRegla(MensajesDeUsuarios.SoloDireccion, ReglasDeDireccion.PuedeCambiarFunciones(
            Situacion(otra), quien, De(otra, Direccion), [Ventas]));
    }

    [Fact]
    public void Nadie_desactiva_su_propio_acceso()
    {
        EsRegla(MensajesDeUsuarios.NoPuedesDesactivarte,
            ReglasDeDireccion.PuedeDesactivar(Situacion(quien), quien, De(quien, Direccion)));
    }

    [Fact]
    public void Desactivar_a_alguien_sin_Direccion_lo_hace_cualquiera_con_el_permiso()
    {
        Assert.True(ReglasDeDireccion.PuedeDesactivar(Situacion(otra), quien, De(Guid.CreateVersion7(), Ventas)).EsExito);
    }

    [Fact]
    public void Desactivar_a_alguien_de_Direccion_lo_hace_solo_Direccion()
    {
        var persona = De(otra, Direccion);

        EsRegla(MensajesDeUsuarios.SoloDireccion, ReglasDeDireccion.PuedeDesactivar(Situacion(otra), quien, persona));
        Assert.True(ReglasDeDireccion.PuedeDesactivar(Situacion(quien, otra), quien, persona).EsExito);
    }

    [Fact]
    public void Restablecer_la_propia_contrasena_desde_usuarios_se_rechaza()
    {
        EsRegla(MensajesDeUsuarios.NoPuedesRestablecerTuContrasena,
            ReglasDeDireccion.PuedeRestablecerContrasena(Situacion(quien), quien, De(quien, Direccion)));
    }

    [Fact]
    public void Restablecer_la_contrasena_de_una_persona_desactivada_se_rechaza()
    {
        var persona = De(otra, Ventas);
        persona.Desactivar();

        EsRegla(MensajesDeUsuarios.Desactivada,
            ReglasDeDireccion.PuedeRestablecerContrasena(Situacion(quien), quien, persona));
    }

    [Fact]
    public void La_contrasena_de_alguien_de_Direccion_solo_la_restablece_Direccion()
    {
        Assert.True(ReglasDeDireccion.PuedeRestablecerContrasena(Situacion(otra), quien, De(Guid.CreateVersion7(), Ventas)).EsExito);
        EsRegla(MensajesDeUsuarios.SoloDireccion,
            ReglasDeDireccion.PuedeRestablecerContrasena(Situacion(otra), quien, De(otra, Direccion)));
        Assert.True(ReglasDeDireccion.PuedeRestablecerContrasena(
            Situacion(quien, otra), quien, De(otra, Direccion)).EsExito);
    }

    [Fact]
    public void Restablecer_el_segundo_factor_sigue_las_reglas_de_la_contrasena()
    {
        EsRegla(MensajesDeUsuarios.NoPuedesRestablecerTuSegundoFactor,
            ReglasDeDireccion.PuedeRestablecerSegundoFactor(Situacion(quien), quien, De(quien, Direccion)));
        var desactivada = De(otra, Ventas);
        desactivada.Desactivar();
        EsRegla(MensajesDeUsuarios.Desactivada,
            ReglasDeDireccion.PuedeRestablecerSegundoFactor(Situacion(quien), quien, desactivada));
        EsRegla(MensajesDeUsuarios.SoloDireccion,
            ReglasDeDireccion.PuedeRestablecerSegundoFactor(Situacion(otra), quien, De(otra, Direccion)));
        Assert.True(ReglasDeDireccion.PuedeRestablecerSegundoFactor(
            Situacion(otra), quien, De(Guid.CreateVersion7(), Ventas)).EsExito);
        Assert.True(ReglasDeDireccion.PuedeRestablecerSegundoFactor(
            Situacion(quien, otra), quien, De(otra, Direccion)).EsExito);
    }
}
