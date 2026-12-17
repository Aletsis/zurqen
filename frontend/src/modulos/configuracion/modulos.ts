import type { Modulo } from './api.ts'

/**
 * Lo que la pantalla de módulos dice de cada uno (RF-NUC-13), sin React para probarlo aparte. Repite las reglas del
 * servidor solo para explicarlas antes del clic; el servidor igual las valida.
 */
export type EstadoDeModulo = {
  modulo: Modulo
  /** Nombres de los módulos de los que depende, en el orden del catálogo. */
  necesita: string[]
  /** Dependencias inactivas: hay que activarlas antes. */
  faltan: string[]
  /** Módulos activos que dependen de este: hay que desactivarlos antes. */
  loUsan: string[]
}

export function estadosDeModulos(modulos: readonly Modulo[]): EstadoDeModulo[] {
  const nombre = (clave: string) => modulos.find((m) => m.clave === clave)?.nombre ?? clave
  const activo = (clave: string) => modulos.some((m) => m.clave === clave && m.activo)
  return modulos.map((modulo) => ({
    modulo,
    necesita: modulo.dependencias.map(nombre),
    faltan: modulo.dependencias.filter((d) => !activo(d)).map(nombre),
    loUsan: modulos.filter((m) => m.activo && m.dependencias.includes(modulo.clave)).map((m) => m.nombre),
  }))
}

/** Por qué no se puede usar el botón del módulo ahora, o null si se puede. */
export function impedimento({ modulo, faltan, loUsan }: EstadoDeModulo): string | null {
  if (modulo.base) return null
  if (modulo.activo) return loUsan.length > 0 ? `Para desactivarlo, primero desactiva: ${loUsan.join(', ')}.` : null
  if (!modulo.contratado) return 'Tu plan no incluye este módulo.'
  return faltan.length > 0 ? `Para activarlo, primero activa: ${faltan.join(', ')}.` : null
}
