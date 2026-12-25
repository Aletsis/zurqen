import type { ComponentType } from 'react'
import type { Permiso } from '../sesion/permisos.ts'

/** Lo que un módulo publica para aparecer en el menú, en Inicio y en las rutas de la aplicación. */
export interface DefinicionDeModulo {
  /**
   * Clave del módulo del servidor al que pertenece (RF-NUC-13); la sesión dice cuáles están activos en la empresa.
   * Configuración es parte del Núcleo, que siempre está activo.
   */
  clave: string
  ruta: string
  nombre: string
  /** Lo que ya se puede hacer en él: se lee en Inicio. */
  descripcion: string
  /**
   * El menú solo muestra el módulo a quien tiene al menos uno de estos permisos (RF-NUC-03); sin la lista, a todos.
   * El servidor igual niega lo no permitido.
   */
  permisos?: readonly Permiso[]
  pagina: ComponentType
  /** Cuánto espera a que alguien lo atienda: va junto a su nombre en el menú. No muestra nada si no hay pendientes. */
  contador?: ComponentType
}
