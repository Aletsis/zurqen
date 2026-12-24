using Microsoft.Extensions.Hosting;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Infraestructura.Pac;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Infraestructura;

/// <summary>S3, D10: qué PAC y qué ambientes ofrece cada servidor.</summary>
public sealed class ProveedoresDePacTests
{
    private readonly PacFalso real = new();
    private readonly PacSimulado simulado = new(TimeProvider.System);

    [Fact]
    public void El_simulado_solo_existe_en_desarrollo()
    {
        var enDesarrollo = Proveedores.De(Environments.Development, false, simulado, real);
        var enElServidor = Proveedores.De(Environments.Production, true, simulado, real);

        Assert.Equal([simulado, real], enDesarrollo.Todos);
        Assert.Same(simulado, enDesarrollo.Buscar("Simulado", AmbienteDelPac.Pruebas));
        Assert.Equal([real], enElServidor.Todos);
        Assert.Null(enElServidor.Buscar("Simulado", AmbienteDelPac.Pruebas));
    }

    [Fact]
    public void Produccion_se_ofrece_solo_si_el_servidor_la_habilita_y_el_PAC_la_tiene()
    {
        var apagada = Proveedores.De(Environments.Production, false, real);
        var habilitada = Proveedores.De(Environments.Development, true, simulado, real);

        Assert.Equal([AmbienteDelPac.Pruebas], apagada.AmbientesDe(real));
        Assert.Null(apagada.Buscar("Falso", AmbienteDelPac.Produccion));
        Assert.Same(real, apagada.Buscar("Falso", AmbienteDelPac.Pruebas));
        Assert.Equal([AmbienteDelPac.Pruebas, AmbienteDelPac.Produccion], habilitada.AmbientesDe(real));
        Assert.Same(real, habilitada.Buscar("Falso", AmbienteDelPac.Produccion));
        Assert.Null(habilitada.Buscar("Simulado", AmbienteDelPac.Produccion));
        Assert.Null(habilitada.Buscar("Otro", AmbienteDelPac.Pruebas));
    }
}
