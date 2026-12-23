export const FACTURACION = {
  ruta: '/facturacion',
  nombre: 'Facturación',
  descripcion:
    'CFDI 4.0 de ingreso de contado (PUE) y a crédito (PPD), complemento de pagos, cancelación y facturas de proveedores descargadas del SAT.',
}

export const RUTA_FACTURAS = `${FACTURACION.ruta}/facturas`

export const METODOS_DE_PAGO: Readonly<Record<string, string>> = { PUE: 'De contado (PUE)', PPD: 'A crédito (PPD)' }

const IMPUESTOS: Readonly<Record<string, string>> = { '001': 'ISR', '002': 'IVA', '003': 'IEPS' }

const PORCENTAJE = new Intl.NumberFormat('es-MX', { style: 'percent', maximumFractionDigits: 4 })
const DIA = new Intl.DateTimeFormat('es-MX', { dateStyle: 'medium', timeZone: 'America/Mexico_City' })

export const nombreDelImpuesto = (clave: string): string => IMPUESTOS[clave] ?? clave

/** "IVA 16 %" o "IVA exento"; la tasa llega como "0.160000". */
export const nombreDelTraslado = (impuesto: string, tasa: string | null): string =>
  `${nombreDelImpuesto(impuesto)} ${tasa === null ? 'exento' : PORCENTAJE.format(Number(tasa)).replace('%', ' %')}`

export const enDia = (fecha: string): string => DIA.format(new Date(fecha))
