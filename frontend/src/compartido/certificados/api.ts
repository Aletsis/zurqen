import { api } from '../api/cliente.ts'
import { exigir } from '../api/errores.ts'
import type { components } from '../api/esquema.ts'

export type Certificados = components['schemas']['CertificadosDto']
export type Certificado = components['schemas']['CertificadoDto']

/** La misma en el inicio y en Configuración: al subir uno, el aviso del inicio ya lo sabe. */
export const CONSULTA_DE_CERTIFICADOS = ['certificados']

/** El CSD y la e.firma en uso, solo sus datos públicos (RF-NUC-07, RF-NUC-08); exige ConfigurarCertificados. */
export const obtenerCertificados = (signal?: AbortSignal): Promise<Certificados> =>
  exigir(api.GET('/api/v1/nucleo/certificados', { signal }))
