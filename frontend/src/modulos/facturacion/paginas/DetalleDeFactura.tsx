import { Fragment, useState } from 'react'
import { useNombreDeClave } from '../../../compartido/catalogos/claves.ts'
import TablaConCursor, { type Columna } from '../../../compartido/componentes/TablaConCursor.tsx'
import { enPesos } from '../../../compartido/montos/monto.ts'
import type { Factura, Venta } from '../api.ts'
import { IVAS_DE_VENTA, MESES, METODOS_DE_PAGO, enHoraDeExpedicion, sinDescuento } from '../textos.ts'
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
  { titulo: 'Cantidad', numerica: true, celda: (p) => <span className="monto">{p.cantidad}</span> },
  { titulo: 'Precio sin IVA', numerica: true, celda: (p) => <span className="monto">{enPesos(p.valorUnitario)}</span> },
  { titulo: 'Importe', numerica: true, celda: (p) => <span className="monto">{enPesos(p.importe)}</span> },
]

/** RF-FAC-12: con lo que le toca del descuento sobre el total, como va en el CFDI. */
const DESCUENTO: Columna<Partida> = {
  titulo: 'Descuento',
  numerica: true,
  celda: (p) => <span className="monto">{sinDescuento(p.descontado) ? '—' : `−${enPesos(p.descontado)}`}</span>,
}

const COLUMNAS_DE_VENTA: readonly Columna<Venta & { id: string }>[] = [
  { titulo: 'Folio', celda: (v) => v.folio },
  { titulo: 'IVA', celda: (v) => IVAS_DE_VENTA[v.iva] },
  { titulo: 'Total', numerica: true, celda: (v) => <span className="monto">{enPesos(v.total)}</span> },
]

const POR_PAGINA = 50

/** RF-FAC-14: las de una factura global, por partes porque pueden ser miles. */
function Ventas({ ventas }: { ventas: readonly Venta[] }) {
  const [visibles, setVisibles] = useState(POR_PAGINA)
  return (
    <TablaConCursor
      etiqueta="Ventas"
      columnas={COLUMNAS_DE_VENTA}
      filas={ventas.slice(0, visibles).map((v, i) => ({ ...v, id: String(i) }))}
      vacia=""
      hayMas={ventas.length > visibles}
      cargandoMas={false}
      onCargarMas={() => setVisibles((n) => n + POR_PAGINA)}
    />
  )
}

/** Una factura ya emitida, o un borrador para quien no lo captura. */
export default function DetalleDeFactura({ factura }: { factura: Factura }) {
  const { cliente, emision, timbre, global } = factura
  const formaPago = useNombreDeClave('FormaPago', factura.formaPago)
  const usoCfdi = useNombreDeClave('UsoCfdi', factura.usoCfdi)
  const datos: [string, string | null][] = [
    ['Folio', emision && emision.folio],
    ['Fecha', emision && enHoraDeExpedicion(emision.fecha)],
    ['Folio fiscal', timbre && timbre.uuid.toUpperCase()],
    ['Timbrada', timbre && enHoraDeExpedicion(timbre.fecha)],
    ['Cliente', cliente.nombre],
    ['RFC', cliente.rfc ?? 'Sin datos fiscales'],
    ['Nombre fiscal', cliente.nombreFiscal],
    ['Periodo', global && `${global.periodicidad}, ${MESES[Number(global.mes) - 1]} de ${global.anio}`],
    ['Ventas', global && String(global.ventas.length)],
    ['Sucursal', factura.sucursal.nombre],
    ['Serie', factura.serie.nombre],
    ['Pago', METODOS_DE_PAGO[factura.metodoPago]],
    ['Forma de pago', formaPago],
    ['Uso de CFDI', usoCfdi],
    ['Retención de ISR', factura.retencionDeIsrQuitada ? 'Le tocaba y se quitó al capturarla' : null],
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
      {global ? (
        <Ventas ventas={global.ventas} />
      ) : (
        <TablaConCursor
          etiqueta="Partidas"
          columnas={factura.partidas.every((p) => sinDescuento(p.descontado)) ? COLUMNAS : [...COLUMNAS, DESCUENTO]}
          // Un producto puede ir en varias partidas: lo que distingue a cada una es su lugar.
          filas={factura.partidas.map((p, i) => ({ ...p, id: String(i) }))}
          vacia=""
          hayMas={false}
          cargandoMas={false}
          onCargarMas={() => {}}
        />
      )}
      <ResumenDeTotales totales={factura.totales} />
    </>
  )
}
