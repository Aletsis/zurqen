// Cliente HTTP único para la API de ZURQEN; lo usan la web y las apps Tauri.
export const API_URL: string = import.meta.env.VITE_API_URL ?? 'http://localhost:5080'

export class ApiError extends Error {
  readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

export async function apiGet<T>(ruta: string, signal?: AbortSignal): Promise<T> {
  const res = await fetch(`${API_URL}${ruta}`, {
    headers: { Accept: 'application/json' },
    signal,
  })
  if (!res.ok) {
    throw new ApiError(res.status, `GET ${ruta} respondió ${res.status}`)
  }
  return (await res.json()) as T
}
