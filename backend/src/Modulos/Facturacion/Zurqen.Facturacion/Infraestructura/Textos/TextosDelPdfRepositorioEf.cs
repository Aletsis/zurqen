using Microsoft.EntityFrameworkCore;
using Zurqen.Facturacion.Aplicacion.Textos;
using Zurqen.Facturacion.Dominio.Textos;
using Zurqen.Facturacion.Infraestructura.Datos;

namespace Zurqen.Facturacion.Infraestructura.Textos;

public sealed class TextosDelPdfRepositorioEf(FacturacionDbContext db) : ITextosDelPdfRepositorio
{
    public Task<TextosDelPdf?> ObtenerAsync(CancellationToken ct) => db.TextosDelPdf.SingleOrDefaultAsync(ct);

    public void Agregar(TextosDelPdf textos) => db.TextosDelPdf.Add(textos);
}
