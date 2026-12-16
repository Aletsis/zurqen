import { api } from '../../compartido/api/cliente.ts'
import { exigir } from '../../compartido/api/errores.ts'
import type { components } from '../../compartido/api/esquema.ts'

export type MatrizDePermisos = components['schemas']['MatrizDePermisosDto']
export type PermisosDeFuncion = components['schemas']['PermisosDeFuncion']

/** Catálogo de permisos y funciones de la empresa activa con sus permisos (RF-NUC-03); exige ConfigurarPermisos. */
export const obtenerPermisos = (signal?: AbortSignal): Promise<MatrizDePermisos> =>
  exigir(api.GET('/api/v1/nucleo/permisos', { signal }))

/** Cada función indicada (por id) queda con exactamente esos permisos; regresa la matriz resultante. */
export const cambiarPermisos = (funciones: PermisosDeFuncion[]): Promise<MatrizDePermisos> =>
  exigir(api.PUT('/api/v1/nucleo/permisos', { body: { funciones } }))
