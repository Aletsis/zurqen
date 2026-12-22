const PESOS = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN', maximumFractionDigits: 6 })
const MILES = new Intl.NumberFormat('es-MX', { minimumFractionDigits: 2, maximumFractionDigits: 6 })

/**
 * Los montos llegan como texto ("1234.50") y así se formatean, sin pasar por `number`, que podría perder centavos. El
 * navegador solo los muestra: los totales los calcula el servidor.
 */
type Monto = `${number}`

/** "$1,234.50", con más decimales solo si los tiene. */
export const enPesos = (monto: string): string => PESOS.format(monto as Monto)

/** "1,234.50", para editarlo; el servidor acepta las comas. */
export const conComas = (monto: string): string => MILES.format(monto as Monto)
