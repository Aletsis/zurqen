using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Infraestructura;

namespace Zurqen.Compartido.Tests.Infraestructura;

public sealed class MultiempresaTests
{
    [Fact]
    public void Sin_establecer_no_hay_empresa_activa()
    {
        Assert.Null(new EmpresaActual().EmpresaId);
    }

    [Fact]
    public void La_empresa_activa_se_establece_una_sola_vez_por_alcance()
    {
        var actual = new EmpresaActual();
        var empresa = Guid.CreateVersion7();

        actual.Establecer(empresa);
        actual.Establecer(empresa);

        Assert.Equal(empresa, actual.EmpresaId);
        Assert.Throws<InvalidOperationException>(() => actual.Establecer(Guid.CreateVersion7()));
        Assert.Equal(empresa, actual.EmpresaId);
        Assert.Throws<ArgumentException>(() => new EmpresaActual().Establecer(Guid.Empty));
    }

    [Fact]
    public void Varios_modulos_comparten_la_misma_empresa_activa_por_peticion()
    {
        var servicios = new ServiceCollection().AgregarMultiempresa().AgregarMultiempresa();
        using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        var actual = alcance.ServiceProvider.GetRequiredService<EmpresaActual>();

        Assert.Same(actual, alcance.ServiceProvider.GetRequiredService<IEmpresaActual>());
        Assert.Equal(2, servicios.Count);
        using var otro = proveedor.CreateScope();
        Assert.NotSame(actual, otro.ServiceProvider.GetRequiredService<EmpresaActual>());
    }

    [Fact]
    public void UsarZurqen_guarda_el_historial_en_el_esquema_del_modulo_y_registra_los_interceptores()
    {
        var opciones = new DbContextOptionsBuilder()
            .UsarZurqen("Host=localhost;Database=x", new EmpresaActual(), "comercial").Options;

        var relacional = RelationalOptionsExtension.Extract(opciones);
        var interceptores = opciones.FindExtension<CoreOptionsExtension>()!.Interceptors!;

        Assert.Equal(ConfiguracionDatos.TablaDeMigraciones, relacional.MigrationsHistoryTableName);
        Assert.Equal("comercial", relacional.MigrationsHistoryTableSchema);
        Assert.Contains(interceptores, i => i is EmpresaRlsInterceptor);
        Assert.Contains(interceptores, i => i is AsignarEmpresaInterceptor);
    }

    [Fact]
    public async Task Asignar_empresa_sin_contexto_no_hace_nada()
    {
        var interceptor = new AsignarEmpresaInterceptor(new EmpresaActual());
        var datos = new DbContextEventData(null!, (_, _) => string.Empty, null);
        var resultado = InterceptionResult<int>.SuppressWithResult(3);

        Assert.Equal(resultado, interceptor.SavingChanges(datos, resultado));
        Assert.Equal(resultado, await interceptor.SavingChangesAsync(datos, resultado));
    }
}
