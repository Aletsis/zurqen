import type { Sesion } from '../sesion/api.ts'
import { tieneAlguno } from '../sesion/permisos.ts'
import type { DefinicionDeModulo } from './definicion.ts'

/**
 * Si el módulo está activo en la empresa de la sesión (RF-NUC-13). Uno que todavía no tiene página es un aviso de lo
 * que viene y no depende de la empresa.
 */
export const estaActivo = (sesion: Sesion, modulo: DefinicionDeModulo) =>
  modulo.pagina === undefined || sesion.modulos.includes(modulo.clave)

/** Los que van en el menú: activos en la empresa y con alguno de sus permisos (RF-NUC-03). */
export const modulosDelMenu = (sesion: Sesion, modulos: readonly DefinicionDeModulo[]) =>
  modulos.filter((m) => estaActivo(sesion, m) && tieneAlguno(sesion, m.permisos))
