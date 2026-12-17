import { createContext, useContext } from 'react'
import type { Sesion } from './api.ts'

export type EstadoDeSesion =
  | { tipo: 'cargando' }
  /**
   * `vencida`: había una sesión y la API dejó de aceptarla (inactividad, contraseña cambiada en otro lado).
   * `cerrada`: la persona cerró su sesión a propósito; quien entre después no regresa a su página.
   */
  | { tipo: 'sin-sesion'; vencida: boolean; cerrada?: true }
  /** La contraseña fue correcta y falta el código del segundo factor (RF-NUC-02); todavía no hay sesión. */
  | { tipo: 'segundo-factor' }
  | { tipo: 'con-sesion'; sesion: Sesion }

export interface ContextoDeSesion {
  estado: EstadoDeSesion
  /** Lanza un ApiError con el mensaje del servidor si no pudo entrar. */
  iniciar(correo: string, contrasena: string): Promise<void>
  /** Termina de entrar con el código de la app de autenticación. */
  verificar(codigo: string): Promise<void>
  /** Termina de entrar con un código de recuperación (cada uno sirve una vez). */
  recuperar(codigo: string): Promise<void>
  cerrar(): Promise<void>
  cambiarContrasena(actual: string, nueva: string): Promise<void>
  /** Vuelve a leer la sesión, por ejemplo después de activar el segundo factor. */
  recargar(): Promise<void>
}

export const SesionContexto = createContext<ContextoDeSesion | null>(null)

export function useSesion(): ContextoDeSesion {
  const contexto = useContext(SesionContexto)
  if (contexto === null) throw new Error('useSesion debe usarse dentro de <ProveedorDeSesion>.')
  return contexto
}
