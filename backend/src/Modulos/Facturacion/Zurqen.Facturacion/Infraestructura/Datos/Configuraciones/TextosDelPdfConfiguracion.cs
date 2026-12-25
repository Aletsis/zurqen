using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Facturacion.Dominio.Textos;

namespace Zurqen.Facturacion.Infraestructura.Datos.Configuraciones;

internal sealed class TextosDelPdfConfiguracion : IEntityTypeConfiguration<TextosDelPdf>
{
    public void Configure(EntityTypeBuilder<TextosDelPdf> e)
    {
        // Lo que se muestra dice algo.
        e.ToTable("textos_del_pdf", t => t.HasCheckConstraint(
            "ck_textos_del_pdf_completos",
            "(NOT fijo_mostrar OR fijo_texto IS NOT NULL) AND (NOT de_contado_mostrar OR de_contado_texto IS NOT NULL) "
            + "AND (NOT de_credito_mostrar OR de_credito_texto IS NOT NULL)"));
        Texto(x => x.Fijo);
        Texto(x => x.DeContado);
        Texto(x => x.DeCredito);
        // Uno por empresa.
        e.HasIndex(x => x.EmpresaId).IsUnique();

        void Texto(Expression<Func<TextosDelPdf, TextoDelPdf?>> cual) =>
            e.ComplexProperty(cual!, t => t.Property(x => x.Texto).HasMaxLength(TextoDelPdf.LongitudMaxima));
    }
}
