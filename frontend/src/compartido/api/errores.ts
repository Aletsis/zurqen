/** Falla de la API, con el mensaje en español que trae su ProblemDetails (RFC 9457). */
export class ApiError extends Error {
  readonly status: number

  /** Mensajes por campo de un 400 de validación (vacío en otros errores). */
  readonly errores: Readonly<Record<string, readonly string[]>>

  /** El ProblemDetails completo, con sus extensiones (por ejemplo `desbloqueoEn` en un 423). */
  readonly problema: Readonly<Record<string, unknown>>

  constructor(status: number, message: string, problema: Record<string, unknown> = {}) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.problema = problema
    this.errores = (problema.errors as Record<string, string[]> | undefined) ?? {}
  }
}

type ProblemDetails = { title?: string | null; detail?: string | null }

type Respuesta<T> = { data?: T; error?: unknown; response: Response }

/** Espera la respuesta y regresa sus datos, o lanza un ApiError con el mensaje del servidor. */
export async function exigir<T>(peticion: Promise<Respuesta<T>>): Promise<T> {
  const { data, error, response } = await peticion
  if (response.ok && data !== undefined) return data
  throw fallo(response, error)
}

/** Para respuestas sin cuerpo (204): termina si la API respondió bien, o lanza un ApiError. */
export async function cumplir(peticion: Promise<Respuesta<unknown>>): Promise<void> {
  const { error, response } = await peticion
  if (!response.ok) throw fallo(response, error)
}

function fallo(response: Response, error: unknown): ApiError {
  const problema = typeof error === 'object' && error !== null ? (error as Record<string, unknown>) : undefined
  return new ApiError(response.status, mensajeDe(problema) ?? `La API respondió ${response.status}.`, problema)
}

function mensajeDe(problema: ProblemDetails | undefined): string | undefined {
  return problema?.detail ?? problema?.title ?? undefined
}

/** Lo que se le muestra a la persona cuando una operación falla. */
export const mensajeDeError = (e: unknown): string =>
  e instanceof Error ? e.message : 'No se pudo completar la operación.'
