using Zurqen.Nucleo.Dominio.Modulos;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>RF-NUC-13: la fila guarda quién activó o desactivó el módulo y cuándo; desactivar no lo borra.</summary>
public sealed class ModuloDeEmpresaTests
{
    private static readonly DateTimeOffset Lunes = new(2027, 1, 4, 16, 0, 0, TimeSpan.Zero);
    private static readonly Guid Ana = Guid.CreateVersion7();
    private static readonly Guid Beto = Guid.CreateVersion7();

    [Fact]
    public void Se_activa_con_fecha_y_persona()
    {
        var modulo = ModuloDeEmpresa.Activar("comercial", Lunes, Ana);

        Assert.Equal("comercial", modulo.Clave);
        Assert.True(modulo.Activo);
        Assert.Equal(Lunes, modulo.ActivadoEn);
        Assert.Equal(Ana, modulo.ActivadoPor);
        Assert.Null(modulo.DesactivadoEn);
        Assert.Null(modulo.DesactivadoPor);
    }

    [Fact]
    public void Desactivar_conserva_la_activacion_y_reactivar_limpia_la_desactivacion()
    {
        var modulo = ModuloDeEmpresa.Activar("comercial", Lunes, Ana);

        modulo.Desactivar(Lunes.AddDays(1), Beto);

        Assert.False(modulo.Activo);
        Assert.Equal((Lunes, Ana), (modulo.ActivadoEn, modulo.ActivadoPor));
        Assert.Equal((Lunes.AddDays(1), Beto), (modulo.DesactivadoEn, modulo.DesactivadoPor));

        modulo.Reactivar(Lunes.AddDays(2), null);

        Assert.True(modulo.Activo);
        Assert.Equal((Lunes.AddDays(2), (Guid?)null), (modulo.ActivadoEn, modulo.ActivadoPor));
        Assert.Null(modulo.DesactivadoEn);
        Assert.Null(modulo.DesactivadoPor);
    }
}
