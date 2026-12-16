using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>RF-NUC-02: el segundo factor de una persona y quién debe tenerlo (S1, D6).</summary>
public sealed class SegundoFactorTests
{
    [Fact]
    public void Una_persona_nueva_no_tiene_segundo_factor()
    {
        var usuario = Crear.Usuario();

        Assert.False(usuario.SegundoFactorActivo);
        Assert.Null(usuario.ClaveDelAutenticador);
        Assert.Null(usuario.UltimoPasoDelAutenticador);
        Assert.Empty(usuario.CodigosDeRecuperacion);
    }

    [Fact]
    public void Preparar_guarda_la_clave_sin_activarlo_y_una_nueva_reemplaza_a_la_anterior()
    {
        var usuario = Crear.Usuario();
        var sello = usuario.SelloDeSeguridad;

        Assert.True(usuario.PrepararSegundoFactor("primera").EsExito);
        Assert.True(usuario.PrepararSegundoFactor("segunda").EsExito);

        Assert.Equal("segunda", usuario.ClaveDelAutenticador);
        Assert.False(usuario.SegundoFactorActivo);
        Assert.Equal(sello, usuario.SelloDeSeguridad);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Preparar_exige_una_clave(string? clave)
    {
        Assert.ThrowsAny<ArgumentException>(() => Crear.Usuario().PrepararSegundoFactor(clave!));
    }

    [Fact]
    public void Activar_guarda_el_paso_y_los_codigos_y_cierra_las_otras_sesiones()
    {
        var usuario = Crear.Usuario();
        usuario.PrepararSegundoFactor("clave");
        var sello = usuario.SelloDeSeguridad;

        var resultado = usuario.ActivarSegundoFactor(77, ["a", "b"]);

        Assert.True(resultado.EsExito);
        Assert.True(usuario.SegundoFactorActivo);
        Assert.Equal(77, usuario.UltimoPasoDelAutenticador);
        Assert.Equal(["a", "b"], usuario.CodigosDeRecuperacion);
        Assert.NotEqual(sello, usuario.SelloDeSeguridad);
    }

    [Fact]
    public void Sin_preparar_no_se_puede_activar()
    {
        var usuario = Crear.Usuario();

        var error = usuario.ActivarSegundoFactor(1, ["a"]).Error;

        Assert.Equal(new ErrorDeRegla("Primero inicia la activación del segundo factor para obtener el código QR."), error);
        Assert.False(usuario.SegundoFactorActivo);
    }

    [Fact]
    public void Ya_activo_no_se_puede_preparar_ni_activar_otra_vez()
    {
        var usuario = Crear.ConSegundoFactor();

        var preparar = usuario.PrepararSegundoFactor("otra").Error;
        var activar = usuario.ActivarSegundoFactor(2000, ["x"]).Error;

        Assert.Equal(new ErrorDeConflicto("Ya tienes activado el segundo factor."), preparar);
        Assert.Equal(new ErrorDeConflicto("Ya tienes activado el segundo factor."), activar);
        Assert.Equal("cifrada-1", usuario.ClaveDelAutenticador);
        Assert.Equal(1000, usuario.UltimoPasoDelAutenticador);
    }

    [Fact]
    public void Un_paso_solo_se_acepta_si_es_posterior_al_ultimo()
    {
        var usuario = Crear.ConSegundoFactor();

        Assert.False(usuario.UsarPasoDelAutenticador(999));
        Assert.False(usuario.UsarPasoDelAutenticador(1000));
        Assert.True(usuario.UsarPasoDelAutenticador(1001));
        Assert.False(usuario.UsarPasoDelAutenticador(1001));
        Assert.Equal(1001, usuario.UltimoPasoDelAutenticador);
    }

    [Fact]
    public void Sin_paso_anterior_se_acepta_cualquiera()
    {
        var usuario = Crear.Usuario();
        usuario.PrepararSegundoFactor("clave");

        Assert.True(usuario.UsarPasoDelAutenticador(5));
        Assert.Equal(5, usuario.UltimoPasoDelAutenticador);
    }

    [Fact]
    public void Un_codigo_de_recuperacion_sirve_una_sola_vez()
    {
        var usuario = Crear.ConSegundoFactor();
        var cifrado = new CodigosFalsos().Cifrar("uno");

        Assert.True(usuario.UsarCodigoDeRecuperacion(cifrado));
        Assert.False(usuario.UsarCodigoDeRecuperacion(cifrado));
        Assert.Equal(2, usuario.CodigosDeRecuperacion.Count);
        Assert.False(usuario.UsarCodigoDeRecuperacion("no existe"));
    }

    [Fact]
    public void Sin_segundo_factor_activo_ningun_codigo_de_recuperacion_sirve()
    {
        var usuario = Crear.ConSegundoFactor();
        usuario.RestablecerSegundoFactor();

        Assert.False(usuario.UsarCodigoDeRecuperacion(new CodigosFalsos().Cifrar("uno")));
    }

    [Fact]
    public void Restablecer_quita_todo_y_cierra_las_sesiones()
    {
        var usuario = Crear.ConSegundoFactor();
        var sello = usuario.SelloDeSeguridad;

        usuario.RestablecerSegundoFactor();

        Assert.False(usuario.SegundoFactorActivo);
        Assert.Null(usuario.ClaveDelAutenticador);
        Assert.Null(usuario.UltimoPasoDelAutenticador);
        Assert.Empty(usuario.CodigosDeRecuperacion);
        Assert.NotEqual(sello, usuario.SelloDeSeguridad);
        Assert.True(usuario.PrepararSegundoFactor("nueva").EsExito);
    }

    [Theory]
    [InlineData(new[] { Funcion.Direccion }, true)]
    [InlineData(new[] { Funcion.Ventas, Funcion.Direccion }, true)]
    [InlineData(new[] { Funcion.Ventas }, false)]
    [InlineData(new[] { Funcion.Administracion }, false)]
    [InlineData(new[] { Funcion.Ventas, Funcion.Administracion }, false)]
    public void Sin_ajustes_solo_Direccion_lo_exige(Funcion[] funciones, bool obligatorio)
    {
        Assert.Equal(obligatorio, ReglaDeSegundoFactor.EsObligatorio(funciones, ReglaDeSegundoFactor.SinAjustes));
        Assert.Empty(ReglaDeSegundoFactor.SinAjustes);
    }

    [Fact]
    public void La_empresa_puede_exigirlo_a_otras_funciones()
    {
        var exigidas = new HashSet<Funcion> { Funcion.Ventas };

        Assert.True(ReglaDeSegundoFactor.EsObligatorio([Funcion.Ventas], exigidas));
        Assert.False(ReglaDeSegundoFactor.EsObligatorio([Funcion.Administracion], exigidas));
    }

    [Fact]
    public void Debe_activarlo_quien_lo_tiene_obligatorio_y_no_lo_tiene()
    {
        var direccion = Membresia.Crear(Guid.CreateVersion7(), [Funcion.Direccion]).Valor;
        var ventas = Membresia.Crear(Guid.CreateVersion7(), [Funcion.Ventas]).Valor;

        Assert.True(ReglaDeSegundoFactor.DebeActivar(Crear.Usuario(), direccion, ReglaDeSegundoFactor.SinAjustes));
        Assert.False(ReglaDeSegundoFactor.DebeActivar(Crear.ConSegundoFactor(), direccion, ReglaDeSegundoFactor.SinAjustes));
        Assert.False(ReglaDeSegundoFactor.DebeActivar(Crear.Usuario(), ventas, ReglaDeSegundoFactor.SinAjustes));
    }
}
