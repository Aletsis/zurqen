/** Falla de la API, con el mensaje en español que trae su ProblemDetails (RFC 9457). */
export class ApiError extends Error {
  readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.name = 'ApiError'
    this.status = status
  }
}

type ProblemDetails = { title?: string | null; detail?: string | null }

type Respuesta<T> = { data?: T; error?: unknown; response: Response }

/** Espera la respuesta y regresa sus datos, o lanza un ApiError con el mensaje del servidor. */
export async function exigir<T>(peticion: Promise<Respuesta<T>>): Promise<T> {
  const { data, error, response } = await peticion
  if (response.ok && data !== undefined) return data
  throw new ApiError(response.status, mensajeDe(error) ?? `La API respondió ${response.status}.`)
}

function mensajeDe(error: unknown): string | undefined {
  if (typeof error !== 'object' || error === null) return undefined
  const problema = error as ProblemDetails
  return problema.detail ?? problema.title ?? undefined
}
