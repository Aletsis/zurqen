import { createContext, useContext } from 'react'
import type { Sesion } from './api.ts'

export type EstadoDeSesion =
  | { tipo: 'cargando' }
  /** `vencida`: había una sesión y la API dejó de aceptarla (inactividad, contraseña cambiada en otro lado). */
  | { tipo: 'sin-sesion'; vencida: boolean }
  | { tipo: 'con-sesion'; sesion: Sesion }

export interface ContextoDeSesion {
  estado: EstadoDeSesion
  /** Lanza un ApiError con el mensaje del servidor si no pudo entrar. */
  iniciar(correo: string, contrasena: string): Promise<void>
  cerrar(): Promise<void>
  cambiarContrasena(actual: string, nueva: string): Promise<void>
}

export const SesionContexto = createContext<ContextoDeSesion | null>(null)

export function useSesion(): ContextoDeSesion {
  const contexto = useContext(SesionContexto)
  if (contexto === null) throw new Error('useSesion debe usarse dentro de <ProveedorDeSesion>.')
  return contexto
}
