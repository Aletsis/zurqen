import type { CuentaDePac, Factura, Venta } from './api.ts'

export const FACTURACION = {
  ruta: '/facturacion',
  nombre: 'Facturación',
  descripcion: 'Facturas CFDI 4.0 de contado y a crédito: captura, timbrado y descarga del PDF y el XML.',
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

export const AMBIENTES: Readonly<Record<CuentaDePac['ambiente'], string>> = {
  Pruebas: 'Pruebas, sin validez fiscal',
  Produccion: 'Producción',
}

export const ACCESOS: Readonly<Record<CuentaDePac['acceso'], string>> = {
  Token: 'Token',
  UsuarioYContrasena: 'Usuario y contraseña',
}

export type Periodicidad = NonNullable<Factura['global']>['periodicidad']

export const PERIODICIDADES: Readonly<Record<Periodicidad, string>> = {
  Diaria: 'Diaria',
  Semanal: 'Semanal',
  Quincenal: 'Quincenal',
  Mensual: 'Mensual',
}

export const IVAS_DE_VENTA: Readonly<Record<Venta['iva'], string>> = {
  Tasa16: '16 %',
  Tasa8: '8 % (frontera)',
  Tasa0: '0 %',
  Exento: 'Exento',
}

const NOMBRE_DEL_MES = new Intl.DateTimeFormat('es-MX', { month: 'long' })

/** De enero a diciembre. */
export const MESES: readonly string[] = Array.from({ length: 12 }, (_, mes) => NOMBRE_DEL_MES.format(new Date(2026, mes)))

const IMPUESTOS: Readonly<Record<string, string>> = { '001': 'ISR', '002': 'IVA', '003': 'IEPS' }

const PORCENTAJE = new Intl.NumberFormat('es-MX', { style: 'percent', maximumFractionDigits: 4 })
const DIA = new Intl.DateTimeFormat('es-MX', { dateStyle: 'medium', timeZone: 'America/Mexico_City' })

const DIA_Y_HORA = new Intl.DateTimeFormat('es-MX', { dateStyle: 'medium', timeStyle: 'short' })

export const nombreDelImpuesto = (clave: string): string => IMPUESTOS[clave] ?? clave

/** "IVA 16 %" o "IVA exento"; la tasa llega como "0.160000". */
export const nombreDelTraslado = (impuesto: string, tasa: string | null): string =>
  `${nombreDelImpuesto(impuesto)} ${tasa === null ? 'exento' : PORCENTAJE.format(Number(tasa)).replace('%', ' %')}`

export const enDia = (fecha: string): string => DIA.format(new Date(fecha))

/** Un instante, en la hora de quien lo ve. */
export const enDiaYHora = (instante: string): string => DIA_Y_HORA.format(new Date(instante))

/** La hora del lugar de expedición o la del timbre, que llegan sin zona horaria: se muestran tal cual, sin convertirlas. */
export const enHoraDeExpedicion = (fecha: string): string => DIA_Y_HORA.format(new Date(fecha))

/** El servidor siempre manda el monto descontado, aunque no haya. */
export const sinDescuento = (monto: string) => monto === '0.00'
