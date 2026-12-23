import type { Factura } from './api.ts'

export const FACTURACION = {
  ruta: '/facturacion',
  nombre: 'Facturación',
  descripcion:
    'CFDI 4.0 de ingreso de contado (PUE) y a crédito (PPD), complemento de pagos, cancelación y facturas de proveedores descargadas del SAT.',
}

export const RUTA_FACTURAS = `${FACTURACION.ruta}/facturas`

export const METODOS_DE_PAGO: Readonly<Record<string, string>> = { PUE: 'De contado (PUE)', PPD: 'A crédito (PPD)' }

export const ESTADOS: Readonly<Record<Factura['estado'], string>> = {
  Borrador: 'Borrador',
  PorTimbrar: 'Por timbrar',
  Timbrada: 'Timbrada',
  Rechazada: 'Rechazada',
  Vencida: 'Vencida',
  Descartada: 'Descartada',
}

const IMPUESTOS: Readonly<Record<string, string>> = { '001': 'ISR', '002': 'IVA', '003': 'IEPS' }

const PORCENTAJE = new Intl.NumberFormat('es-MX', { style: 'percent', maximumFractionDigits: 4 })
const DIA = new Intl.DateTimeFormat('es-MX', { dateStyle: 'medium', timeZone: 'America/Mexico_City' })

const DIA_Y_HORA = new Intl.DateTimeFormat('es-MX', { dateStyle: 'medium', timeStyle: 'short' })

export const nombreDelImpuesto = (clave: string): string => IMPUESTOS[clave] ?? clave

/** "IVA 16 %" o "IVA exento"; la tasa llega como "0.160000". */
export const nombreDelTraslado = (impuesto: string, tasa: string | null): string =>
  `${nombreDelImpuesto(impuesto)} ${tasa === null ? 'exento' : PORCENTAJE.format(Number(tasa)).replace('%', ' %')}`

export const enDia = (fecha: string): string => DIA.format(new Date(fecha))

/** La hora del lugar de expedición, que llega sin zona horaria: se muestra tal cual, sin convertirla. */
export const enHoraDeExpedicion = (fecha: string): string => DIA_Y_HORA.format(new Date(fecha))
