using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Design;
using Zurqen.Compartido.Infraestructura;

namespace Zurqen.Comercial.Infraestructura.Datos;

/// <summary>Usada por <c>dotnet ef</c>. Las migraciones corren con el rol dueño (zurqen_owner).</summary>
[ExcludeFromCodeCoverage(Justification = "Solo la usa dotnet ef; CI la ejercita con herramientas/migraciones.sh.")]
public sealed class ComercialDbContextFactory : IDesignTimeDbContextFactory<ComercialDbContext>
{
    public ComercialDbContext CreateDbContext(string[] args) =>
        new(ComercialDbContext.Opciones(
            Environment.GetEnvironmentVariable("ZURQEN_MIGRACIONES_CS")
                ?? "Host=localhost;Database=zurqen;Username=zurqen_owner;Password=zurqen_owner_dev",
            new EmpresaActual()));
}
