import { Fragment } from 'react'
import TablaConCursor, { type Columna } from '../../../compartido/componentes/TablaConCursor.tsx'
import { enPesos } from '../../../compartido/montos/monto.ts'
import type { Factura } from '../api.ts'
import { METODOS_DE_PAGO } from '../textos.ts'
import ResumenDeTotales from './ResumenDeTotales.tsx'

type Partida = Factura['partidas'][number] & { id: string }

const COLUMNAS: readonly Columna<Partida>[] = [
  {
    titulo: 'Producto o servicio',
    celda: (p) => (
      <>
        {p.descripcion}
        {p.numeroIdentificacion && <small className="ayuda">{p.numeroIdentificacion}</small>}
      </>
    ),
  },
  { titulo: 'Cantidad', celda: (p) => <span className="monto">{p.cantidad}</span> },
  { titulo: 'Precio sin IVA', celda: (p) => <span className="monto">{enPesos(p.valorUnitario)}</span> },
  { titulo: 'Importe', celda: (p) => <span className="monto">{enPesos(p.importe)}</span> },
]

/** Una factura para quien la consulta y no la captura. */
export default function DetalleDeFactura({ factura }: { factura: Factura }) {
  const { cliente } = factura
  const datos: [string, string | null][] = [
    ['Cliente', cliente.nombre],
    ['RFC', cliente.rfc ?? 'Sin datos fiscales'],
    ['Nombre fiscal', cliente.nombreFiscal],
    ['Sucursal', factura.sucursal.nombre],
    ['Serie', factura.serie.nombre],
    ['Pago', METODOS_DE_PAGO[factura.metodoPago]],
    ['Forma de pago', factura.formaPago],
    ['Uso de CFDI', factura.usoCfdi],
    ['Observaciones', factura.observaciones],
  ]
  return (
    <>
      <dl className="datos">
        {datos.map(
          ([nombre, valor]) =>
            valor && (
              <Fragment key={nombre}>
                <dt>{nombre}</dt>
                <dd>{valor}</dd>
              </Fragment>
            ),
        )}
      </dl>
      <TablaConCursor
        etiqueta="Partidas"
        columnas={COLUMNAS}
        // Un producto puede ir en varias partidas: lo que distingue a cada una es su lugar.
        filas={factura.partidas.map((p, i) => ({ ...p, id: String(i) }))}
        vacia=""
        hayMas={false}
        cargandoMas={false}
        onCargarMas={() => {}}
      />
      <ResumenDeTotales totales={factura.totales} />
    </>
  )
}
