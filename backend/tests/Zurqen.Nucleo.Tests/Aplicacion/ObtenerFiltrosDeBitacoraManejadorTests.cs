using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>RF-NUC-05 (S1, PR 8): opciones de los filtros de Configuración › Bitácora.</summary>
public sealed class ObtenerFiltrosDeBitacoraManejadorTests
{
    private readonly BitacoraRepositorioFalso repositorio = new();
    private readonly Guid empresaId = Guid.CreateVersion7();

    [Fact]
    public async Task Regresa_las_personas_de_la_empresa_activa_y_las_acciones_registradas()
    {
        var ana = new PersonaDeLaBitacora(Guid.CreateVersion7(), "Ana López", "ana@empresa.mx");
        repositorio.Personas.Add(ana);
        repositorio.Acciones.AddRange(["sesion.iniciada", "usuario.creado"]);

        var filtros = (await new ObtenerFiltrosDeBitacoraManejador(repositorio, new ContextoFijo(empresaId, null))
            .ManejarAsync(new ObtenerFiltrosDeBitacora(), default)).Valor;

        Assert.Equal(empresaId, repositorio.EmpresaConsultada);
        Assert.Equal([new PersonaDeBitacoraDto(ana.Id, "Ana López", "ana@empresa.mx")], filtros.Personas);
        Assert.Equal(["sesion.iniciada", "usuario.creado"], filtros.Acciones);
    }

    [Fact]
    public async Task Sin_empresa_activa_es_un_error_de_programacion()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ObtenerFiltrosDeBitacoraManejador(repositorio, new ContextoFijo(null, null))
                .ManejarAsync(new ObtenerFiltrosDeBitacora(), default));
    }
}
