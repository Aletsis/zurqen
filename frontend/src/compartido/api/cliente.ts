// Cliente HTTP único para la API de ZURQEN, tipado con el esquema generado desde OpenAPI.
// No escribas tipos de la API a mano: corre `pnpm api:tipos` después de compilar el backend.
import createClient from 'openapi-fetch'
import type { paths } from './esquema.ts'

export const API_URL: string = import.meta.env.VITE_API_URL ?? 'http://localhost:5080'

export const api = createClient<paths>({ baseUrl: API_URL })
