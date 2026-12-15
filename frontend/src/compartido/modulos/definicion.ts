import type { ComponentType } from 'react'

/** Versión del producto en la que se entrega un módulo. */
export type Version = 'V1' | 'V2'

/** Lo que un módulo publica para aparecer en el menú y en las rutas de la aplicación. */
export interface DefinicionDeModulo {
  ruta: string
  nombre: string
  descripcion: string
  version: Version
  /** Sprints del plan en que se construye, por ejemplo «S2 a S4». */
  sprints: string
  /** Página principal; mientras no exista se muestra el aviso de módulo pendiente. */
  pagina?: ComponentType
}
