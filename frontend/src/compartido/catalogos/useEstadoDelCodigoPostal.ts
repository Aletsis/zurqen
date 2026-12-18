import { useQuery } from '@tanstack/react-query'
import { buscarClaveSat } from './api.ts'

/** El estado del código postal, para confirmar que es el correcto; el servidor lo valida al guardar. */
export function useEstadoDelCodigoPostal(codigoPostal: string): string | undefined {
  const { data } = useQuery({
    queryKey: ['catalogo', 'CodigoPostal', codigoPostal],
    queryFn: ({ signal }) => buscarClaveSat('CodigoPostal', codigoPostal, signal),
    enabled: /^\d{5}$/.test(codigoPostal),
    staleTime: Infinity,
  })
  if (data === undefined) return undefined
  return data?.descripcion ?? 'No está vigente en el catálogo del SAT.'
}
