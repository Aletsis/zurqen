import type { Sesion } from '../sesion/api.ts'
import { tieneAlguno } from '../sesion/permisos.ts'
import type { DefinicionDeModulo } from './definicion.ts'

/** Si el módulo está activo en la empresa de la sesión (RF-NUC-13). */
export const estaActivo = (sesion: Sesion, modulo: DefinicionDeModulo) => sesion.modulos.includes(modulo.clave)

/** Los que van en el menú: activos en la empresa y con alguno de sus permisos (RF-NUC-03). */
export const modulosDelMenu = (sesion: Sesion, modulos: readonly DefinicionDeModulo[]) =>
  modulos.filter((m) => estaActivo(sesion, m) && tieneAlguno(sesion, m.permisos))
