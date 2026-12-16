import { api } from '../api/cliente.ts'
import { cumplir, exigir } from '../api/errores.ts'
import type { components } from '../api/esquema.ts'

export type Sesion = components['schemas']['SesionDto']
export type InicioDeSesion = components['schemas']['InicioDeSesionDto']
export type ActivacionIniciada = components['schemas']['ActivacionIniciada']
export type ActivacionConfirmada = components['schemas']['ActivacionConfirmada']

/** La sesión actual, o null si no hay (la API responde 401). */
export async function obtenerSesion(signal?: AbortSignal): Promise<Sesion | null> {
  const respuesta = await api.GET('/api/v1/nucleo/sesion', { signal })
  return respuesta.response.status === 401 ? null : exigir(Promise.resolve(respuesta))
}

/** Con segundo factor, la contraseña no basta: la sesión llega al verificar el código (RF-NUC-02). */
export const iniciarSesion = (correo: string, contrasena: string): Promise<InicioDeSesion> =>
  exigir(api.POST('/api/v1/nucleo/sesion', { body: { correo, contrasena } }))

export const cerrarSesion = () => cumplir(api.DELETE('/api/v1/nucleo/sesion'))

export const cambiarContrasena = (contrasenaActual: string, contrasenaNueva: string) =>
  cumplir(api.PUT('/api/v1/nucleo/sesion/contrasena', { body: { contrasenaActual, contrasenaNueva } }))

export const verificarSegundoFactor = (codigo: string) =>
  cumplir(api.POST('/api/v1/nucleo/sesion/segundo-factor/verificacion', { body: { codigo } }))

export const usarCodigoDeRecuperacion = (codigo: string) =>
  cumplir(api.POST('/api/v1/nucleo/sesion/segundo-factor/recuperacion', { body: { codigo } }))

/** Cada llamada genera una clave nueva: la anterior deja de servir. */
export const iniciarActivacion = (): Promise<ActivacionIniciada> =>
  exigir(api.POST('/api/v1/nucleo/sesion/segundo-factor/activacion'))

export const confirmarActivacion = (codigo: string): Promise<ActivacionConfirmada> =>
  exigir(api.POST('/api/v1/nucleo/sesion/segundo-factor/activacion/confirmar', { body: { codigo } }))
