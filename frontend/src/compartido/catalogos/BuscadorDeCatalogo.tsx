import { useQuery, useQueryClient } from '@tanstack/react-query'
import type { Ref } from 'react'
import BuscadorConSugerencias from '../formularios/BuscadorConSugerencias.tsx'
import { type CatalogoSat, type ClaveSat, buscarClaveSat, sugerirClavesSat } from './api.ts'

const UN_DIA = 24 * 60 * 60 * 1000
/** Las que regresa el servidor como máximo: si llegan todas, puede haber más. */
const MAXIMO = 20

const nombrar = (c: ClaveSat) => `${c.clave} · ${c.descripcion}`

/**
 * Campo con búsqueda para un catálogo largo del SAT, como el de productos o el de unidades: se escribe una clave o unas
 * palabras y se elige de lo que sugiere el servidor. Para los cortos, `SelectorDeCatalogo`.
 */
export default function BuscadorDeCatalogo(props: {
  catalogo: CatalogoSat
  etiqueta: string
  valor: string
  ayuda?: string
  error?: string
  deshabilitado?: boolean
  ref?: Ref<HTMLInputElement>
  onCambio: (clave: string) => void
}) {
  const { catalogo, valor, onCambio, ...campo } = props
  const consultas = useQueryClient()
  const { data: elegida } = useQuery({
    queryKey: ['catalogo', catalogo, 'clave', valor],
    queryFn: ({ signal }) => buscarClaveSat(catalogo, valor, signal),
    enabled: valor !== '',
    staleTime: UN_DIA,
  })

  return (
    <BuscadorConSugerencias
      {...campo}
      elegido={elegida ? nombrar(elegida) : valor}
      consulta={['catalogo', catalogo]}
      vigenciaDeLasSugerencias={UN_DIA}
      buscar={async (texto, signal) => {
        const opciones = await sugerirClavesSat(catalogo, texto, signal)
        return { opciones, hayMas: opciones.length === MAXIMO }
      }}
      idDe={(c) => c.clave}
      nombrar={nombrar}
      alFallar="No se pudo buscar en el catálogo del SAT"
      onElegir={(clave) => {
        if (clave) consultas.setQueryData(['catalogo', catalogo, 'clave', clave.clave], clave)
        onCambio(clave?.clave ?? '')
      }}
    />
  )
}
