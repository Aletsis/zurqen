using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Tests.Dominio;

public sealed class EntidadTests
{
    private sealed class Documento : EntidadDeEmpresa;

    [Fact]
    public void Una_entidad_nueva_tiene_UUID_v7_y_fecha_de_alta_en_UTC()
    {
        var antes = DateTimeOffset.UtcNow;

        var documento = new Documento();

        Assert.Equal(7, documento.Id.Version);
        Assert.InRange(documento.CreadoEn, antes, DateTimeOffset.UtcNow);
        Assert.Equal(TimeSpan.Zero, documento.CreadoEn.Offset);
    }

    [Fact]
    public void La_empresa_se_asigna_una_sola_vez_y_nunca_vacia()
    {
        var documento = new Documento();
        var empresa = Guid.CreateVersion7();

        Assert.False(documento.TieneEmpresa);
        documento.AsignarEmpresa(empresa);
        documento.AsignarEmpresa(empresa);

        Assert.True(documento.TieneEmpresa);
        Assert.Equal(empresa, documento.EmpresaId);
        Assert.Throws<InvalidOperationException>(() => documento.AsignarEmpresa(Guid.CreateVersion7()));
        Assert.Throws<ArgumentException>(() => new Documento().AsignarEmpresa(Guid.Empty));
    }
}
