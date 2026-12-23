import { useQuery } from '@tanstack/react-query'
import { type KeyboardEvent, type Ref, useEffect, useId, useState } from 'react'
import Campo from './Campo.tsx'
import { useRetrasado } from './useRetrasado.ts'

export type Sugerencias<T> = {
  opciones: readonly T[]
  /** Hay más de las que se muestran: se pide escribir más. */
  hayMas: boolean
}

/**
 * Campo con búsqueda en el servidor: se escriben unas palabras y se elige de lo que sugiere, con el ratón o con el teclado
 * (flechas, Enter y Esc). Lo escrito sin elegir se descarta al salir; dejarlo vacío quita lo elegido.
 */
export default function BuscadorConSugerencias<T>(props: {
  etiqueta: string
  /** Lo elegido, como se muestra mientras no se busca; "" si no hay nada. */
  elegido: string
  /** Con qué se recuerdan las sugerencias de este campo. */
  consulta: readonly string[]
  buscar: (texto: string, signal: AbortSignal) => Promise<Sugerencias<T>>
  vigenciaDeLasSugerencias?: number
  idDe: (opcion: T) => string
  nombrar: (opcion: T) => string
  /** Lo que se dice si no se pudo buscar, antes del mensaje del servidor. */
  alFallar: string
  ayuda?: string
  error?: string
  deshabilitado?: boolean
  ref?: Ref<HTMLInputElement>
  /** null si se vació el campo. */
  onElegir: (opcion: T | null) => void
}) {
  const { etiqueta, elegido, consulta, buscar, vigenciaDeLasSugerencias, idDe, nombrar, alFallar } = props
  const { ayuda, error, deshabilitado = false, ref, onElegir } = props
  const id = useId()
  /** null cuando no se está buscando: el campo muestra lo elegido. */
  const [texto, setTexto] = useState<string | null>(null)
  const [activa, setActiva] = useState(0)
  const buscando = (texto ?? '').trim()
  const buscado = useRetrasado(buscando)
  const abierto = buscando !== ''

  const { data, error: falla } = useQuery({
    queryKey: [...consulta, 'sugerencias', buscado],
    queryFn: ({ signal }) => buscar(buscado, signal),
    enabled: abierto && buscado !== '',
    staleTime: vigenciaDeLasSugerencias,
  })
  // Mientras se escribe, las sugerencias son de lo anterior: no se ofrecen, para no elegir una que no corresponde.
  const alDia = abierto && buscado === buscando
  const opciones = (alDia && data?.opciones) || []
  const estado = !abierto
    ? undefined
    : alDia && falla
      ? `${alFallar}: ${falla.message}`
      : !alDia || !data
        ? 'Buscando…'
        : data.opciones.length === 0
          ? `Nada coincide con «${buscando}».`
          : data.hayMas
            ? `Las ${data.opciones.length} más parecidas. Escribe más para afinar.`
            : undefined
  const idDeOpcion = (i: number) => `${id}-opcion-${i}`
  const idDeActiva = opciones.length > 0 ? idDeOpcion(activa) : undefined

  useEffect(() => {
    if (idDeActiva) document.getElementById(idDeActiva)?.scrollIntoView?.({ block: 'nearest' })
  }, [idDeActiva])

  function elegir(opcion: T) {
    onElegir(opcion)
    setTexto(null)
  }

  function escribir(nuevo: string) {
    setTexto(nuevo)
    setActiva(0)
    if (nuevo.trim() === '' && elegido !== '') onElegir(null)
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
            value={texto ?? elegido}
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
              {opciones.map((o, i) => (
                <li
                  key={idDe(o)}
                  id={idDeOpcion(i)}
                  role="option"
                  aria-selected={i === activa}
                  // El campo conserva el foco: si lo perdiera, la lista se cerraría antes del clic.
                  onMouseDown={(e) => e.preventDefault()}
                  onClick={() => elegir(o)}
                >
                  {nombrar(o)}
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
