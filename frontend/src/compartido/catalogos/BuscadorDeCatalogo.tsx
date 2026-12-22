import { useQuery, useQueryClient } from '@tanstack/react-query'
import { type KeyboardEvent, type Ref, useEffect, useId, useState } from 'react'
import Campo from '../formularios/Campo.tsx'
import { useRetrasado } from '../formularios/useRetrasado.ts'
import { type CatalogoSat, type ClaveSat, buscarClaveSat, sugerirClavesSat } from './api.ts'

const UN_DIA = 24 * 60 * 60 * 1000
/** Las que regresa el servidor como máximo: si llegan todas, puede haber más. */
const MAXIMO = 20

const nombrar = (c: ClaveSat) => `${c.clave} · ${c.descripcion}`

/**
 * Campo con búsqueda para un catálogo largo del SAT, como el de productos o el de unidades: se escribe una clave o unas
 * palabras y se elige de lo que sugiere el servidor, con el ratón o con el teclado (flechas, Enter y Esc). Lo escrito sin
 * elegir se descarta al salir; dejarlo vacío quita la clave. Para los cortos, `SelectorDeCatalogo`.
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
  const { catalogo, etiqueta, valor, ayuda, error, deshabilitado = false, ref, onCambio } = props
  const id = useId()
  const consultas = useQueryClient()
  /** null cuando no se está buscando: el campo muestra la clave elegida. */
  const [texto, setTexto] = useState<string | null>(null)
  const [activa, setActiva] = useState(0)
  const buscar = (texto ?? '').trim()
  const buscado = useRetrasado(buscar)
  const abierto = buscar !== ''

  const { data: elegida } = useQuery({
    queryKey: ['catalogo', catalogo, 'clave', valor],
    queryFn: ({ signal }) => buscarClaveSat(catalogo, valor, signal),
    enabled: valor !== '',
    staleTime: UN_DIA,
  })
  const { data: sugeridas, error: falla } = useQuery({
    queryKey: ['catalogo', catalogo, 'sugerencias', buscado],
    queryFn: ({ signal }) => sugerirClavesSat(catalogo, buscado, signal),
    enabled: abierto && buscado !== '',
    staleTime: UN_DIA,
  })
  // Mientras se escribe, las sugerencias son de lo anterior: no se ofrecen, para no elegir una que no corresponde.
  const alDia = abierto && buscado === buscar
  const opciones = (alDia && sugeridas) || []
  const estado = !abierto
    ? undefined
    : alDia && falla
      ? `No se pudo buscar en el catálogo del SAT: ${falla.message}`
      : !alDia || !sugeridas
        ? 'Buscando…'
        : sugeridas.length === 0
          ? `Nada coincide con «${buscar}».`
          : sugeridas.length === MAXIMO
            ? `Las ${MAXIMO} más parecidas. Escribe más para afinar.`
            : undefined
  const idDeOpcion = (i: number) => `${id}-opcion-${i}`
  const idDeActiva = opciones.length > 0 ? idDeOpcion(activa) : undefined

  useEffect(() => {
    if (idDeActiva) document.getElementById(idDeActiva)?.scrollIntoView?.({ block: 'nearest' })
  }, [idDeActiva])

  function elegir(clave: ClaveSat) {
    consultas.setQueryData(['catalogo', catalogo, 'clave', clave.clave], clave)
    onCambio(clave.clave)
    setTexto(null)
  }

  function escribir(nuevo: string) {
    setTexto(nuevo)
    setActiva(0)
    if (nuevo.trim() === '' && valor !== '') onCambio('')
  }

  function alTeclear(e: KeyboardEvent) {
    if (!abierto || !['ArrowDown', 'ArrowUp', 'Enter', 'Escape'].includes(e.key)) return
    // Con la búsqueda abierta, Enter no envía el formulario ni Esc cierra el diálogo.
    e.preventDefault()
    const n = opciones.length
    if (e.key === 'Escape') setTexto(null)
    else if (n === 0) return
    else if (e.key === 'Enter') elegir(opciones[activa])
    else setActiva((activa + (e.key === 'ArrowDown' ? 1 : n - 1)) % n)
  }

  return (
    <Campo etiqueta={etiqueta} error={error} ayuda={ayuda}>
      {(control) => (
        <>
          <input
            {...control}
            ref={ref}
            role="combobox"
            aria-autocomplete="list"
            aria-expanded={opciones.length > 0}
            aria-controls={`${id}-lista`}
            aria-activedescendant={idDeActiva}
            value={texto ?? (elegida ? nombrar(elegida) : valor)}
            required
            maxLength={100}
            autoComplete="off"
            spellCheck={false}
            readOnly={deshabilitado}
            onFocus={(e) => e.target.select()}
            onChange={(e) => escribir(e.target.value)}
            onKeyDown={alTeclear}
            onBlur={() => setTexto(null)}
          />
          {opciones.length > 0 && (
            <ul id={`${id}-lista`} className="sugerencias" role="listbox" aria-label={etiqueta}>
              {opciones.map((c, i) => (
                <li
                  key={c.clave}
                  id={idDeOpcion(i)}
                  role="option"
                  aria-selected={i === activa}
                  // El campo conserva el foco: si lo perdiera, la lista se cerraría antes del clic.
                  onMouseDown={(e) => e.preventDefault()}
                  onClick={() => elegir(c)}
                >
                  {nombrar(c)}
                </li>
              ))}
            </ul>
          )}
          <small className="ayuda" role="status">
            {estado}
          </small>
        </>
      )}
    </Campo>
  )
}
