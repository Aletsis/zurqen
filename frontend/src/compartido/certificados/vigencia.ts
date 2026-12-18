import type { Certificado } from './api.ts'

/** Textos de la vigencia de un certificado (RF-NUC-07), sin React para probarlos aparte. */

// El día en que vence es el del centro de México, como lo cuenta el servidor, no el de quien mira la pantalla.
const DIA = new Intl.DateTimeFormat('es-MX', { dateStyle: 'long', timeZone: 'America/Mexico_City' })

export const formatearDia = (iso: string) => DIA.format(new Date(iso))

const cuando = ({ diasParaVencer: dias, vigenteHasta }: Certificado): string => {
  if (dias === 0) return 'hoy'
  if (dias === 1) return 'mañana'
  return `en ${dias} días, el ${formatearDia(vigenteHasta)}`
}

/**
 * Por qué hay que cambiar el certificado, o null si está bien. El estado lo decide el servidor, que avisa desde 30 días
 * antes de que venza.
 * @param nombre con su artículo: "El CSD", "La e.firma".
 */
export function avisoDeVigencia(nombre: string, certificado: Certificado): string | null {
  switch (certificado.estado) {
    case 'PorVencer':
      return `${nombre} vence ${cuando(certificado)}. Renueva en el SAT y sube los archivos nuevos.`
    case 'Vencido':
      return `${nombre} venció el ${formatearDia(certificado.vigenteHasta)} y ya no sirve. Sube los archivos nuevos.`
    case 'DeOtroRfc':
      return `${nombre} es del RFC ${certificado.rfc}, que ya no es el de la empresa. Sube los archivos del RFC actual.`
    default:
      return null
  }
}
