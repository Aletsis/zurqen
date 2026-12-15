using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Zurqen.Nucleo.Aplicacion.Multiempresa;
using Zurqen.Nucleo.Dominio.Comun;

namespace Zurqen.Nucleo.Infraestructura.Multiempresa;

/// <summary>
/// Antes de guardar, asigna la empresa activa a las entidades nuevas que aún no la tienen.
/// Si una entidad trae otra empresa, RLS la rechaza en la base de datos.
/// </summary>
public sealed class AsignarEmpresaInterceptor(IEmpresaActual empresaActual) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        AsignarEmpresa(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        AsignarEmpresa(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void AsignarEmpresa(DbContext? contexto)
    {
        if (contexto is null)
        {
            return;
        }

        var nuevas = contexto.ChangeTracker.Entries<EntidadDeEmpresa>()
            .Where(e => e.State == EntityState.Added && !e.Entity.TieneEmpresa);

        foreach (var entrada in nuevas)
        {
            entrada.Entity.AsignarEmpresa(empresaActual.EmpresaId
                ?? throw new InvalidOperationException("No hay empresa activa para guardar datos de empresa."));
        }
    }
}
