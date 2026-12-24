import { useQuery } from '@tanstack/react-query'
import { type AvisosDeTimbrado, obtenerAvisos } from './api.ts'

/** Todo lo que cambia cuando cambia una factura: el listado y los avisos. */
export const FACTURAS = ['facturas'] as const

/**
 * Lo que hay que atender. No se consulta cada cierto tiempo: cada petición renueva la sesión, y no debe quedarse abierta sola
 * (RNF-SEG-04).
 */
export const useAvisosDeTimbrado = (activa = true): AvisosDeTimbrado | undefined =>
  useQuery({
    queryKey: [...FACTURAS, 'avisos'],
    queryFn: ({ signal }) => obtenerAvisos(signal),
    enabled: activa,
  }).data
