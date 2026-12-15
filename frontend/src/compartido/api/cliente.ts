// Cliente HTTP único para la API de ZURQEN, tipado con el esquema generado desde OpenAPI.
// No escribas tipos de la API a mano: corre `pnpm api:tipos` después de compilar el backend.
import createClient, { type Middleware } from 'openapi-fetch'
import type { paths } from './esquema.ts'

/**
 * En la web, la API vive en el mismo origen que la página (en desarrollo, Vite hace de proxy; S1 D8), así viaja la
 * cookie de sesión. Las apps de Tauri definen VITE_API_URL.
 */
export const API_URL: string = import.meta.env.VITE_API_URL ?? globalThis.location.origin

/** Encabezado que la API exige en los métodos que cambian estado (S1, D8). */
export const ENCABEZADO_ANTI_CSRF = 'X-Zurqen'

/** Un 401 de esta ruta es parte del inicio de sesión (credenciales incorrectas o aún sin sesión), no un vencimiento. */
const RUTA_DE_SESION = '/api/v1/nucleo/sesion'

const alVencer = new Set<() => void>()

/** Avisa cuando la API responde 401 a cualquier otra petición: la sesión venció o se cerró. Regresa cómo dejar de oír. */
export function escucharSesionVencida(aviso: () => void): () => void {
  alVencer.add(aviso)
  return () => alVencer.delete(aviso)
}

const sesion: Middleware = {
  onRequest({ request }) {
    request.headers.set(ENCABEZADO_ANTI_CSRF, '1')
    return request
  },
  onResponse({ request, response }) {
    if (response.status === 401 && new URL(request.url).pathname !== RUTA_DE_SESION) {
      alVencer.forEach((aviso) => aviso())
    }
    return response
  },
}

// fetch se busca en cada petición (no al crear el cliente) para que las pruebas lo puedan sustituir.
export const api = createClient<paths>({ baseUrl: API_URL, fetch: (peticion) => globalThis.fetch(peticion) })
api.use(sesion)
