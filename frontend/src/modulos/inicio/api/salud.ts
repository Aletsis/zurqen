import { api } from '../../../compartido/api/cliente.ts'
import { exigir } from '../../../compartido/api/errores.ts'

export const obtenerSalud = (signal?: AbortSignal) => exigir(api.GET('/health', { signal }))
