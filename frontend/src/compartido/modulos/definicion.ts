import type { ComponentType } from 'react'
import type { Permiso } from '../sesion/permisos.ts'

/** Versión del producto en la que se entrega un módulo. */
export type Version = 'V1' | 'V2'

/** Lo que un módulo publica para aparecer en el menú y en las rutas de la aplicación. */
export interface DefinicionDeModulo {
  /**
   * Clave del módulo del servidor al que pertenece (RF-NUC-13); la sesión dice cuáles están activos en la empresa.
   * Configuración es parte del Núcleo, que siempre está activo.
   */
  clave: string
  ruta: string
  nombre: string
  descripcion: string
  version: Version
  /** Sprints del plan en que se construye, por ejemplo «S2 a S4». */
  sprints: string
  /**
   * El menú solo muestra el módulo a quien tiene al menos uno de estos permisos (RF-NUC-03); sin la lista, a todos.
   * El servidor igual niega lo no permitido.
   */
  permisos?: readonly Permiso[]
  /** Página principal; mientras no exista se muestra el aviso de módulo pendiente. */
  pagina?: ComponentType
  /** Cuánto espera a que alguien lo atienda: va junto a su nombre en el menú. No muestra nada si no hay pendientes. */
  contador?: ComponentType
}
