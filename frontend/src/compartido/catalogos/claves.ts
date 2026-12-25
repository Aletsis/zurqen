import { useQuery } from '@tanstack/react-query'
import { type CatalogoSat, type ClaveSat, listarClavesSat } from './api.ts'

const UN_DIA = 24 * 60 * 60 * 1000

/** Las claves de un catálogo corto del SAT; casi nunca cambian. */
export const useClavesSat = (catalogo: CatalogoSat) =>
  useQuery({
    queryKey: ['catalogo', catalogo],
    queryFn: ({ signal }) => listarClavesSat(catalogo, signal),
    staleTime: UN_DIA,
  })

/** "03 · Transferencia electrónica de fondos". */
export const nombrarClave = ({ clave, descripcion }: ClaveSat) => `${clave} · ${descripcion}`

/** Una clave ya guardada con su nombre; sola si no se pudo leer el catálogo o ya no está vigente. */
export function useNombreDeClave(catalogo: CatalogoSat, clave: string): string {
  const encontrada = useClavesSat(catalogo).data?.find((c) => c.clave === clave)
  return encontrada ? nombrarClave(encontrada) : clave
}
