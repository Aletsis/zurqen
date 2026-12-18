using Microsoft.EntityFrameworkCore;
using Zurqen.Nucleo.Aplicacion.Certificados;
using Zurqen.Nucleo.Dominio.Certificados;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Infraestructura.Certificados;

public sealed class CertificadosRepositorioEf(NucleoDbContext db) : ICertificadosRepositorio
{
    public async Task<IReadOnlyList<Certificado>> ListarActivosAsync(CancellationToken ct) =>
        await db.Certificados.AsNoTracking().Where(c => c.Activo).ToListAsync(ct);

    public Task<Certificado?> ObtenerActivoParaCambiarAsync(TipoDeCertificado tipo, CancellationToken ct) =>
        db.Certificados.SingleOrDefaultAsync(c => c.Activo && c.Tipo == tipo, ct);

    public Task BloquearAsync(CancellationToken ct) => db.BloquearEmpresaAsync(ct);

    public void Agregar(Certificado certificado) => db.Certificados.Add(certificado);
}
