import type { components } from '../api/esquema.ts'
import type { Sesion } from './api.ts'

export type Permiso = components['schemas']['Permiso']

/**
 * La persona tiene al menos uno de los permisos (RF-NUC-03); si no se pide ninguno, siempre. Solo sirve para ocultar lo
 * que no puede usar: el servidor igual niega lo no permitido.
 */
export const tieneAlguno = (sesion: Sesion, permisos: readonly Permiso[] = []): boolean =>
  permisos.length === 0 || permisos.some((p) => sesion.permisos.includes(p))
