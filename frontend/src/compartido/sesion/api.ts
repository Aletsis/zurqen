import { api } from '../api/cliente.ts'
import { cumplir, exigir } from '../api/errores.ts'
import type { components } from '../api/esquema.ts'

export type Sesion = components['schemas']['SesionDto']

/** La sesión actual, o null si no hay (la API responde 401). */
export async function obtenerSesion(signal?: AbortSignal): Promise<Sesion | null> {
  const respuesta = await api.GET('/api/v1/nucleo/sesion', { signal })
  return respuesta.response.status === 401 ? null : exigir(Promise.resolve(respuesta))
}

export const iniciarSesion = (correo: string, contrasena: string) =>
  cumplir(api.POST('/api/v1/nucleo/sesion', { body: { correo, contrasena } }))

export const cerrarSesion = () => cumplir(api.DELETE('/api/v1/nucleo/sesion'))

export const cambiarContrasena = (contrasenaActual: string, contrasenaNueva: string) =>
  cumplir(api.PUT('/api/v1/nucleo/sesion/contrasena', { body: { contrasenaActual, contrasenaNueva } }))
