using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Design;

namespace Zurqen.Fiscal.Infraestructura.Datos;

/// <summary>Usada por <c>dotnet ef</c>. Las migraciones corren con el rol dueño (zurqen_owner).</summary>
[ExcludeFromCodeCoverage(Justification = "Solo la usa dotnet ef; CI la ejercita con herramientas/migraciones.sh.")]
public sealed class FiscalDbContextFactory : IDesignTimeDbContextFactory<FiscalDbContext>
{
    public FiscalDbContext CreateDbContext(string[] args) =>
        new(FiscalDbContext.Opciones(Environment.GetEnvironmentVariable("ZURQEN_MIGRACIONES_CS")
            ?? "Host=localhost;Database=zurqen;Username=zurqen_owner;Password=zurqen_owner_dev"));
}
