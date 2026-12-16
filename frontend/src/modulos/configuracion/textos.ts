/** Datos del módulo que usan su definición y sus páginas (separados para no importarse en círculo). */
export const CONFIGURACION = {
  ruta: '/configuracion',
  nombre: 'Configuración',
  descripcion: 'Datos fiscales de la empresa, usuarios y funciones, series de folios, CSD, e.firma y logotipo.',
  sprints: 'S1 y S2',
} as const

/** Ayuda de una casilla con candado en Funciones y permisos (S1, D5). */
export const CANDADO = 'Con candado: Dirección siempre lo conserva para que nadie quede fuera de ZURQEN.'
