import { enPesos } from '../../../compartido/montos/monto.ts'
import type { Totales } from '../api.ts'
import { nombreDelImpuesto, nombreDelTraslado } from '../textos.ts'

/** Subtotal, impuestos y total, como los calculó el servidor. */
export default function ResumenDeTotales({ totales, actualizando }: { totales: Totales; actualizando?: boolean }) {
  const renglones: [string, string][] = [
    ['Subtotal', enPesos(totales.subtotal)],
    ...totales.traslados.map((t): [string, string] => [
      nombreDelTraslado(t.impuesto, t.tasa),
      // Un exento no tiene importe: se muestra lo que se vendió exento.
      t.importe === null ? `sobre ${enPesos(t.base)}` : enPesos(t.importe),
    ]),
    ...totales.retenciones.map((r): [string, string] => [
      `Retención de ${nombreDelImpuesto(r.impuesto)}`,
      `−${enPesos(r.importe)}`,
    ]),
    ['Total', enPesos(totales.total)],
  ]
  return (
    <dl className="totales" aria-label="Totales" aria-busy={actualizando}>
      {renglones.map(([nombre, monto]) => (
        <div key={nombre}>
          <dt>{nombre}</dt>
          <dd>{monto}</dd>
        </div>
      ))}
    </dl>
  )
}
