/**
 * Lo que las pantallas de la empresa (RF-NUC-06) y de los clientes (RF-COM-01) deducen de lo que se escribe. Solo son
 * ayudas: el servidor valida al guardar.
 */

/** RFC genérico del público en general; el SAT solo acepta con él el régimen 616 y el uso S01. */
export const PUBLICO_EN_GENERAL = 'XAXX010101000'

/** Régimen Simplificado de Confianza, en c_RegimenFiscal. */
export const RESICO = '626'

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
