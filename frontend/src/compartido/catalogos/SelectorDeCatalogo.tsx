import { useQuery } from '@tanstack/react-query'
import type { Ref } from 'react'
import Campo from '../formularios/Campo.tsx'
import { type CatalogoSat, type ClaveSat, listarClavesSat } from './api.ts'

const UN_DIA = 24 * 60 * 60 * 1000

/**
 * Lista desplegable de un catálogo corto del SAT. `aplica` deja fuera las claves que no sirven en este caso; la elegida
 * siempre se muestra, aunque ya no aplique o no se pueda leer el catálogo, para no cambiarla sin que la persona lo decida.
 */
export default function SelectorDeCatalogo(props: {
  catalogo: CatalogoSat
  etiqueta: string
  valor: string
  aplica?: (clave: ClaveSat) => boolean
  error?: string
  ref?: Ref<HTMLSelectElement>
  onCambio: (clave: string) => void
}) {
  const { catalogo, etiqueta, valor, aplica = () => true, error, ref, onCambio } = props
  const { data: claves, error: falla } = useQuery({
    queryKey: ['catalogo', catalogo],
    queryFn: ({ signal }) => listarClavesSat(catalogo, signal),
    staleTime: UN_DIA,
  })
  // El servidor las regresa en el orden en que se importaron.
  const visibles = (claves ?? [])
    .filter((c) => c.clave === valor || aplica(c))
    .sort((a, b) => a.clave.localeCompare(b.clave))
  const ayuda = falla
    ? `No se pudo leer el catálogo del SAT: ${falla.message}`
    : claves?.length === 0
      ? 'El catálogo del SAT está vacío: hay que importarlo en el servidor.'
      : undefined

  return (
    <Campo etiqueta={etiqueta} error={error} ayuda={ayuda}>
      {(control) => (
        <select {...control} ref={ref} value={valor} required onChange={(e) => onCambio(e.target.value)}>
          {valor === '' && <option value="">Elige una opción</option>}
          {valor !== '' && !visibles.some((c) => c.clave === valor) && <option value={valor}>{valor}</option>}
          {visibles.map((c) => (
            <option key={c.clave} value={c.clave}>
              {c.clave} · {c.descripcion}
            </option>
          ))}
        </select>
      )}
    </Campo>
  )
}
