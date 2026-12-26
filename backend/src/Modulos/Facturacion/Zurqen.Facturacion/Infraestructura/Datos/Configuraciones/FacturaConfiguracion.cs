using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Dominio.Pac;

namespace Zurqen.Facturacion.Infraestructura.Datos.Configuraciones;

internal sealed class FacturaConfiguracion : IEntityTypeConfiguration<Factura>
{
    public void Configure(EntityTypeBuilder<Factura> e)
    {
        // RF-FAC-01: los datos fiscales del cliente van todos o ninguno, y el origen también.
        e.ToTable("facturas", t =>
        {
            t.HasCheckConstraint(
                "ck_facturas_receptor_completo", "num_nulls(rfc, nombre_fiscal, regimen_fiscal, codigo_postal) IN (0, 4)");
            t.HasCheckConstraint("ck_facturas_origen_completo", "num_nulls(origen_modulo, origen_documento_id) IN (0, 2)");
            t.HasCheckConstraint("ck_facturas_total", "total = subtotal - descuento + total_trasladado - total_retenido");
            // RF-FAC-12
            t.HasCheckConstraint(
                "ck_facturas_descuento",
                "descuento >= 0 AND (descuento = 0 OR descuento < subtotal) AND num_nulls(tipo_de_descuento, valor_de_descuento) IN (0, 2)");
            // RF-FAC-14: la global lleva su periodo y ningún cliente; las demás, al revés.
            t.HasCheckConstraint(
                "ck_facturas_global",
                "num_nulls(periodicidad, mes_de_ventas, anio_de_ventas) = CASE WHEN cliente_id IS NULL THEN 0 ELSE 3 END "
                + "AND (mes_de_ventas BETWEEN 1 AND 12 OR mes_de_ventas IS NULL)");
            // RF-FAC-02: solo un borrador no tiene folio, y lo de la emisión va todo o nada.
            t.HasCheckConstraint(
                "ck_facturas_emision_completa",
                "num_nulls(prefijo_de_serie, folio, fecha_de_expedicion, lugar_de_expedicion, clave_de_emision) "
                + "= CASE WHEN estado = 'Borrador' THEN 5 ELSE 0 END");
            // Lo que espera al PAC está en un estado que lo espera, y lo ya resuelto no.
            t.HasCheckConstraint(
                "ck_facturas_en_turno",
                "CASE WHEN proximo_intento_en IS NULL THEN intento_en_curso_hasta IS NULL "
                + "ELSE estado IN ('PorTimbrar', 'Vencida') AND cuenta_de_pac_id IS NOT NULL AND vence_en IS NOT NULL END");
            t.HasCheckConstraint(
                "ck_facturas_descarte", "(motivo_de_descarte IS NOT NULL) = (estado = 'Descartada')");
        });
        e.Ignore(x => x.Cliente);
        e.Ignore(x => x.Documento);
        e.Ignore(x => x.Global);
        e.Ignore(x => x.DescuentoDelTotal);
        e.Ignore(x => x.Emision);
        e.Ignore(x => x.EsperaAlPac);
        e.Ignore(x => x.SePuedeCambiar);
        e.Ignore(x => x.SePuedeCorregir);
        e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);
        e.Property(x => x.NombreDelCliente).HasMaxLength(300);
        e.Property(x => x.Rfc).HasConversion(r => r!.Valor, v => Rfc.Reconstituir(v)).HasMaxLength(Rfc.LongitudMaxima);
        e.Property(x => x.NombreFiscal).HasMaxLength(300);
        e.Property(x => x.RegimenFiscal).HasMaxLength(3).IsFixedLength();
        e.Property(x => x.CodigoPostal).HasMaxLength(5).IsFixedLength();
        e.Property(x => x.UsoCfdi).HasMaxLength(4);
        e.Property(x => x.MetodoPago).HasMaxLength(3).IsFixedLength();
        e.Property(x => x.FormaPago).HasMaxLength(2).IsFixedLength();
        e.Property(x => x.Observaciones).HasMaxLength(CondicionesDeFactura.LongitudMaximaDeObservaciones);
        e.Property(x => x.Periodicidad).HasConversion<string>().HasMaxLength(10);
        e.Property(x => x.OrigenModulo).HasMaxLength(50);
        e.Property(x => x.Subtotal).HasPrecision(18, 2);
        e.Property(x => x.TipoDeDescuento).HasConversion<string>().HasMaxLength(10);
        e.Property(x => x.ValorDeDescuento).HasPrecision(18, 6);
        e.Property(x => x.Descuento).HasPrecision(18, 2);
        e.Property(x => x.TotalTrasladado).HasPrecision(18, 2);
        e.Property(x => x.TotalRetenido).HasPrecision(18, 2);
        e.Property(x => x.Total).HasPrecision(18, 2);

        e.Property(x => x.PrefijoDeSerie).HasMaxLength(25);
        // Es la hora del reloj en el lugar de expedición, como va en el CFDI: no es un instante en UTC.
        e.Property(x => x.FechaDeExpedicion).HasColumnType("timestamp without time zone");
        e.Property(x => x.LugarDeExpedicion).HasMaxLength(5).IsFixedLength();
        e.Property(x => x.ClaveDeEmision).HasMaxLength(EmisionDeFactura.LongitudMaximaDeClave);
        e.Property(x => x.CodigoDelPac).HasMaxLength(Factura.LongitudMaximaDelCodigo);
        e.Property(x => x.MensajeDelPac).HasMaxLength(Factura.LongitudMaximaDelMensaje);
        e.Property(x => x.MotivoDeDescarte).HasMaxLength(Factura.LongitudMaximaDelDescarte);
        e.HasOne<CuentaDePac>().WithMany().HasForeignKey(x => x.CuentaDePacId).OnDelete(DeleteBehavior.Restrict);

        e.HasMany(x => x.Partidas).WithOne().HasForeignKey(p => p.FacturaId).OnDelete(DeleteBehavior.Cascade);
        e.Navigation(x => x.Partidas).HasField("partidas").UsePropertyAccessMode(PropertyAccessMode.Field);

        e.HasMany(x => x.VentasApartadas).WithOne().HasForeignKey(v => v.FacturaId).OnDelete(DeleteBehavior.Cascade);
        e.Navigation(x => x.VentasApartadas).HasField("ventas").UsePropertyAccessMode(PropertyAccessMode.Field);

        // El listado: por empresa (RLS) y de la más reciente a la más antigua.
        e.HasIndex(x => new { x.EmpresaId, x.Id });
        // Lo que el Worker tiene por preguntarle al PAC.
        e.HasIndex(x => new { x.EmpresaId, x.ProximoIntentoEn }).HasFilter("proximo_intento_en IS NOT NULL");
        // Las que necesitan atención, que cuenta el menú.
        e.HasIndex(x => new { x.EmpresaId, x.Estado }).HasFilter("estado IN ('Rechazada', 'Vencida')");
        // Un folio no se repite, aunque fallara el foliador. Los borradores no tienen y no cuentan.
        e.HasIndex(x => new { x.EmpresaId, x.SerieId, x.Folio }).IsUnique();
    }
}

internal sealed class VentaApartadaConfiguracion : IEntityTypeConfiguration<VentaApartada>
{
    public void Configure(EntityTypeBuilder<VentaApartada> e)
    {
        e.ToTable("ventas_apartadas");
        // El id nace en el dominio: así EF sabe que una agregada a una factura guardada es nueva.
        e.Property(x => x.Id).ValueGeneratedNever();
        e.Property(x => x.Folio).HasMaxLength(VentaDeGlobal.LongitudMaximaDelFolio);
        // RF-FAC-14: una venta está en una sola factura vigente, aunque dos personas capturen a la vez.
        e.HasIndex(x => new { x.EmpresaId, x.SucursalId, x.Folio }).IsUnique();
    }
}

internal sealed class PartidaDeFacturaConfiguracion : IEntityTypeConfiguration<PartidaDeFactura>
{
    public void Configure(EntityTypeBuilder<PartidaDeFactura> e)
    {
        e.ToTable("partidas_de_factura", t =>
        {
            t.HasCheckConstraint("ck_partidas_de_factura_positivas", "cantidad > 0 AND valor_unitario > 0 AND importe > 0");
            // RF-FAC-12: la base de los impuestos debe ser mayor que cero.
            t.HasCheckConstraint(
                "ck_partidas_de_factura_descuento",
                "descuento >= 0 AND descuento < importe AND num_nulls(tipo_de_descuento, valor_de_descuento) IN (0, 2)");
        });
        // El id nace en el dominio: así EF sabe que una partida agregada a una factura guardada es nueva.
        e.Property(x => x.Id).ValueGeneratedNever();
        e.Ignore(x => x.Producto);
        e.Ignore(x => x.DescuentoPropio);
        e.Property(x => x.Descripcion).HasMaxLength(1000);
        e.Property(x => x.NumeroIdentificacion).HasMaxLength(100);
        e.Property(x => x.ClaveProdServ).HasMaxLength(8).IsFixedLength();
        e.Property(x => x.ClaveUnidad).HasMaxLength(3);
        e.Property(x => x.ObjetoImp).HasMaxLength(2).IsFixedLength();
        e.Property(x => x.Cantidad).HasPrecision(18, 6);
        e.Property(x => x.ValorUnitario).HasPrecision(18, 6);
        e.Property(x => x.Importe).HasPrecision(18, 2);
        e.Property(x => x.TipoDeDescuento).HasConversion<string>().HasMaxLength(10);
        e.Property(x => x.ValorDeDescuento).HasPrecision(18, 6);
        e.Property(x => x.Descuento).HasPrecision(18, 2);

        e.HasMany(x => x.Impuestos).WithOne().HasForeignKey(i => i.PartidaId).OnDelete(DeleteBehavior.Cascade);
        e.Navigation(x => x.Impuestos).HasField("impuestos").UsePropertyAccessMode(PropertyAccessMode.Field);
        e.HasIndex(x => new { x.EmpresaId, x.FacturaId });
    }
}

internal sealed class ImpuestoDePartidaConfiguracion : IEntityTypeConfiguration<ImpuestoDePartida>
{
    public void Configure(EntityTypeBuilder<ImpuestoDePartida> e)
    {
        // Un exento no lleva tasa ni importe; los demás, los dos.
        e.ToTable("impuestos_de_partida", t => t.HasCheckConstraint(
            "ck_impuestos_de_partida_exento", "num_nulls(tasa, importe) = CASE WHEN factor = 'Exento' THEN 2 ELSE 0 END"));
        e.Property(x => x.Id).ValueGeneratedNever();
        e.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(10);
        e.Property(x => x.Impuesto).HasMaxLength(3).IsFixedLength();
        e.Property(x => x.Factor).HasMaxLength(6);
        e.Property(x => x.Tasa).HasPrecision(8, 6);
        e.Property(x => x.Base).HasPrecision(18, 2);
        e.Property(x => x.Importe).HasPrecision(18, 2);
        e.HasIndex(x => new { x.EmpresaId, x.PartidaId });
    }
}
