import { ApiError } from '../api/errores.ts'

export const SIN_CONEXION = 'No se pudo conectar con ZURQEN. Revisa tu conexión e intenta de nuevo.'

/** Mensaje para quien intentó entrar; con la cuenta bloqueada, dice a qué hora puede volver a intentar. */
export function mensajeDeInicio(error: unknown): string {
  if (!(error instanceof ApiError)) return SIN_CONEXION
  const desbloqueo = error.problema.desbloqueoEn
  if (error.status === 423 && typeof desbloqueo === 'string') {
    // Reloj de 24 horas: "p. m." ya termina en punto y chocaría con el del final de la oración.
    const hora = new Date(desbloqueo).toLocaleTimeString('es-MX', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' })
    return `Tu cuenta está bloqueada por demasiados intentos fallidos. Podrás intentar de nuevo a las ${hora}.`
  }
  return error.message
}

/** Mensaje de un código del segundo factor rechazado: el del campo, o el de la cuenta (bloqueo, inicio vencido). */
export function mensajeDeCodigo(error: unknown): string {
  const delCampo = error instanceof ApiError ? error.errores.codigo?.[0] : undefined
  return delCampo ?? mensajeDeInicio(error)
}
