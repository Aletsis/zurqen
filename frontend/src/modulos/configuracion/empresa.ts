/** Lo que la pantalla de Empresa deduce de lo que se escribe (RF-NUC-06), sin React para probarlo aparte. */

/** Persona moral o física según el largo del RFC; null mientras no esté completo. */
export function tipoDePersona(rfc: string): 'moral' | 'fisica' | null {
  const largo = rfc.trim().length
  if (largo === 12) return 'moral'
  return largo === 13 ? 'fisica' : null
}

const REGIMEN_DE_CAPITAL =
  / (S ?A( ?B| ?S| ?P ?I)?( DE C ?V)?|S DE R ?L( DE (C ?V|I ?P|M ?I))?|S ?C( DE R ?L)?|A ?C|S EN C)$/

/**
 * Si el nombre termina en el tipo de sociedad ("S.A. de C.V."). El CFDI 4.0 lo pide sin él, como en la constancia; solo
 * se avisa, porque el servidor no puede saber si es parte del nombre.
 */
export const tieneRegimenDeCapital = (razonSocial: string): boolean =>
  REGIMEN_DE_CAPITAL.test(razonSocial.toUpperCase().replace(/[.,]/g, ' ').replace(/\s+/g, ' ').trimEnd())

export const BYTES_MAXIMOS_DEL_LOGOTIPO = 1024 * 1024

/** Por qué no conviene ni enviar ese archivo, o null; el servidor revisa además el contenido (RF-NUC-10). */
export function problemaDelLogotipo(archivo: { type: string; size: number }): string | null {
  if (archivo.type !== 'image/png' && archivo.type !== 'image/jpeg') return 'El logotipo debe ser una imagen PNG o JPEG.'
  return archivo.size > BYTES_MAXIMOS_DEL_LOGOTIPO ? 'El logotipo no puede pesar más de 1 MB.' : null
}
