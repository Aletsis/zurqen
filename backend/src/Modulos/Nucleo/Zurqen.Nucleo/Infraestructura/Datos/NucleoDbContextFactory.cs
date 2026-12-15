using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Zurqen.Compartido.Infraestructura;

namespace Zurqen.Nucleo.Infraestructura.Datos;

/// <summary>Usada por <c>dotnet ef</c>. Las migraciones corren con el rol dueño (zurqen_owner).</summary>
[ExcludeFromCodeCoverage(Justification = "Solo la usa dotnet ef; CI la ejercita con herramientas/migraciones.sh.")]
public sealed class NucleoDbContextFactory : IDesignTimeDbContextFactory<NucleoDbContext>
{
    public NucleoDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("ZURQEN_MIGRACIONES_CS")
            ?? "Host=localhost;Database=zurqen;Username=zurqen_owner;Password=zurqen_owner_dev";
        var builder = new DbContextOptionsBuilder<NucleoDbContext>();
        builder.UsarZurqen(cs, new EmpresaActual(), NucleoDbContext.Esquema);
        return new NucleoDbContext(builder.Options);
    }
}
